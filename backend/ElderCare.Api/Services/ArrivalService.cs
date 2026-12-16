using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>CR-031: ArrivalPhotos:MaxBytes (default 2 MB) and ArrivalPhotos:RetentionDays (default 30, Sumit's decision).</summary>
public record ArrivalPhotoSettings(int MaxBytes, int RetentionDays, int CleanupIntervalMinutes)
{
    public static ArrivalPhotoSettings From(IConfiguration config)
    {
        var s = new ArrivalPhotoSettings(config.GetValue("ArrivalPhotos:MaxBytes", 2 * 1024 * 1024),
            config.GetValue("ArrivalPhotos:RetentionDays", 30), config.GetValue("ArrivalPhotos:CleanupIntervalMinutes", 60));
        if (s.MaxBytes is < 10_000 or > 10 * 1024 * 1024) throw new InvalidOperationException("ArrivalPhotos:MaxBytes must be between 10 KB and 10 MB.");
        if (s.RetentionDays < 1) throw new InvalidOperationException("ArrivalPhotos:RetentionDays must be 1 or more.");
        if (s.CleanupIntervalMinutes < 1) throw new InvalidOperationException("ArrivalPhotos:CleanupIntervalMinutes must be 1 or more.");
        return s;
    }
}

public record ArrivalPhotoFile(byte[] Data, string ContentType);

/// <summary>
/// CR-031: "I've arrived" with a selfie and (optionally) the browser's location.
/// - Only the assigned, verified caregiver; booking Accepted; from 30 minutes before the visit (as CR-005 start); once.
/// - The selfie is stored in the database (ArrivalPhotos table), not on disk: nothing can ever serve it statically, it
///   goes wherever the database goes (the container's /data volume, the Codespaces .demo folder) with no extra path to
///   configure, and deleting it is one statement. The type is checked from the file's own bytes (JPEG / PNG only).
/// - Who may see the selfie (Sumit's decisions): the managing family member, admins and the elder themselves; not the
///   caregiver who took it. Hidden metadata is stripped on the server (PhotoSanitizer) before storing.
/// - The location is admin-only (no maps or geocoding are available, so for a family raw coordinates would add little).
/// - Selfie and location are deleted after RetentionDays (default 30) by <see cref="PurgeExpiredAsync"/>, which the
///   ArrivalPhotoCleanupService runs at startup and then every hour. The arrival time itself is kept with the booking.
/// </summary>
public class ArrivalService(AppDbContext db, TimeProvider clock, ArrivalPhotoSettings settings)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string? DetectImageType(byte[] data) =>
        data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF ? "image/jpeg"
        : data.Length >= 8 && data.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) ? "image/png"
        : null;

    public async Task ArriveAsync(int bookingId, int caregiverId, byte[] photo, double? latitude, double? longitude, double? accuracy)
    {
        var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bookingId)
                ?? throw new BookingException("Booking not found", 404);
        if (b.CaregiverId != caregiverId) throw new BookingException("This visit is not assigned to you", 403);
        if (!await db.Users.AnyAsync(u => u.Id == caregiverId && u.Role == UserRole.Caregiver && u.IsVerified))
            throw new BookingException("Your profile is awaiting verification by our team", 403);
        if (b.ArrivedAt is not null) throw new BookingException("You have already checked in for this visit", 409);
        if (b.Status != BookingStatus.Accepted) throw new BookingException($"Booking is {b.Status}; you can check in only before starting the visit", 409);
        var opensAt = BookingService.EarliestStart(b);
        if (Now < opensAt)
            throw new BookingException($"You can check in from {CareCalendar.FormatLocal(b.Country, opensAt)} ({BookingService.StartWindowMinutes} minutes before the visit)");

        if (photo.Length == 0) throw new BookingException("Please take a selfie to check in");
        if (photo.Length > settings.MaxBytes) throw new BookingException($"The photo is too large (max {settings.MaxBytes / (1024 * 1024.0):0.#} MB)");
        var type = DetectImageType(photo) ?? throw new BookingException("Please send a JPEG or PNG photo");
        photo = PhotoSanitizer.Strip(photo, type); // batch B review: hidden metadata (EXIF/GPS, XMP, comments) removed here too

        if (latitude.HasValue != longitude.HasValue) throw new BookingException("Location needs both latitude and longitude");
        if (latitude is { } lat && (lat is < -90 or > 90 || longitude is < -180 or > 180 || double.IsNaN(lat)))
            throw new BookingException("The location is not valid");
        if (accuracy is { } acc && (acc < 0 || acc > 100_000 || double.IsNaN(acc))) accuracy = null;
        if (latitude is null) accuracy = null;

        var now = Now;
        await using var tx = await db.Database.BeginTransactionAsync();
        var rows = await db.Bookings
            .Where(x => x.Id == bookingId && x.CaregiverId == caregiverId && x.Status == BookingStatus.Accepted && x.ArrivedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ArrivedAt, now).SetProperty(x => x.HasArrivalPhoto, true)
                .SetProperty(x => x.ArrivalLatitude, latitude).SetProperty(x => x.ArrivalLongitude, longitude)
                .SetProperty(x => x.ArrivalAccuracyMeters, accuracy));
        if (rows == 0) throw new BookingException("This visit changed in the meantime. Please refresh and try again.", 409);
        db.ArrivalPhotos.Add(new ArrivalPhoto { BookingId = bookingId, CaregiverId = caregiverId, ContentType = type, Data = photo, CreatedAt = now });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>
    /// The selfie, for the managing family member, admins and the elder themselves (batch B review, Sumit's decision).
    /// Not for the caregiver who took it, nor anyone else: 403.
    /// </summary>
    public async Task<ArrivalPhotoFile> PhotoAsync(int bookingId, int viewerId, UserRole role)
    {
        var b = await db.Bookings.AsNoTracking().Include(x => x.Elder).FirstOrDefaultAsync(x => x.Id == bookingId)
                ?? throw new BookingException("Booking not found", 404);
        var photo = await db.ArrivalPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.BookingId == bookingId);
        var allowed = role switch
        {
            UserRole.Admin => true,
            UserRole.Family => b.Elder?.ManagedByUserId == viewerId,
            UserRole.Elder => b.ElderId == viewerId,
            _ => false,
        };
        if (!allowed) throw new BookingException("You can't see this photo", 403);
        return photo is null
            ? throw new BookingException("There is no arrival photo for this visit (photos are deleted after 30 days)", 404)
            : new ArrivalPhotoFile(photo.Data, photo.ContentType);
    }

    /// <summary>Deletes selfies and locations older than the retention period. Returns how many photos were deleted.</summary>
    public async Task<int> PurgeExpiredAsync()
    {
        var cutoff = Now.AddDays(-settings.RetentionDays);
        var photos = await db.ArrivalPhotos.Where(p => p.CreatedAt < cutoff).ExecuteDeleteAsync();
        await db.Bookings.Where(b => b.ArrivedAt < cutoff && (b.HasArrivalPhoto || b.ArrivalLatitude != null))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.HasArrivalPhoto, false).SetProperty(b => b.ArrivalLatitude, (double?)null)
                .SetProperty(b => b.ArrivalLongitude, (double?)null).SetProperty(b => b.ArrivalAccuracyMeters, (double?)null));
        return photos;
    }
}

/// <summary>CR-031: runs the 30-day selfie/location deletion at startup and then every CleanupIntervalMinutes.</summary>
public class ArrivalPhotoCleanupService(IServiceScopeFactory scopes, ArrivalPhotoSettings settings, ILogger<ArrivalPhotoCleanupService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<ArrivalService>().PurgeExpiredAsync();
                if (deleted > 0) log.LogInformation("Deleted {Count} arrival photo(s) older than {Days} days", deleted, settings.RetentionDays);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "Arrival photo cleanup failed; it will be retried");
            }
            try { await Task.Delay(TimeSpan.FromMinutes(settings.CleanupIntervalMinutes), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
