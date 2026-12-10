using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>Thrown for business-rule violations; mapped to HTTP 400/403/404 by the controllers.</summary>
public class BookingException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>
/// Booking lifecycle: Requested -> Accepted -> InProgress -> Completed.
/// Elders may cancel while Requested/Accepted; a caregiver may release an Accepted booking back to Requested.
/// </summary>
public class BookingService(AppDbContext db, TimeProvider clock)
{
    private IQueryable<Booking> WithDetails() =>
        db.Bookings.Include(b => b.Service).Include(b => b.Elder).Include(b => b.Caregiver);

    public async Task<Booking> CreateAsync(int elderId, CreateBookingRequest req)
    {
        var elder = await db.Users.FindAsync(elderId) ?? throw new BookingException("User not found", 404);
        if (elder.Role != UserRole.Elder) throw new BookingException("Only elders (or their family accounts) can book services", 403);
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == req.ServiceId && s.IsActive)
                      ?? throw new BookingException("Service not found", 404);
        var when = DateTime.SpecifyKind(req.ScheduledAt, DateTimeKind.Utc);
        if (when < clock.GetUtcNow().UtcDateTime.AddMinutes(30))
            throw new BookingException("Please choose a time at least 30 minutes from now");

        var address = string.IsNullOrWhiteSpace(req.Address) ? elder.Address : req.Address.Trim();
        if (string.IsNullOrWhiteSpace(address)) throw new BookingException("An address is required");

        var booking = new Booking
        {
            ElderId = elderId, ServiceOfferingId = service.Id, ScheduledAt = when,
            Address = address, Notes = req.Notes?.Trim() ?? "", CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return await GetAsync(booking.Id);
    }

    public async Task<Booking> GetAsync(int id) =>
        await WithDetails().FirstOrDefaultAsync(b => b.Id == id) ?? throw new BookingException("Booking not found", 404);

    public async Task<List<Booking>> ForUserAsync(int userId, UserRole role) => role switch
    {
        UserRole.Elder => await WithDetails().Where(b => b.ElderId == userId).OrderByDescending(b => b.ScheduledAt).ToListAsync(),
        UserRole.Caregiver => await WithDetails().Where(b => b.CaregiverId == userId).OrderBy(b => b.ScheduledAt).ToListAsync(),
        _ => await WithDetails().OrderByDescending(b => b.CreatedAt).ToListAsync(),
    };

    /// <summary>Open requests matching the caregiver's skills.</summary>
    public async Task<List<Booking>> OpenForCaregiverAsync(int caregiverId)
    {
        var cg = await db.Users.FindAsync(caregiverId) ?? throw new BookingException("User not found", 404);
        var skills = cg.SkillList.ToList();
        return await WithDetails()
            .Where(b => b.Status == BookingStatus.Requested && skills.Contains(b.Service!.Category))
            .OrderBy(b => b.ScheduledAt).ToListAsync();
    }

    public async Task<Booking> AcceptAsync(int bookingId, int caregiverId)
    {
        var cg = await db.Users.FindAsync(caregiverId) ?? throw new BookingException("User not found", 404);
        if (cg.Role != UserRole.Caregiver) throw new BookingException("Only caregivers can accept bookings", 403);
        if (!cg.IsVerified) throw new BookingException("Your profile is awaiting verification by our team", 403);
        var b = await GetAsync(bookingId);
        if (!cg.SkillList.Contains(b.Service!.Category)) throw new BookingException("This service is not in your skills", 403);
        Require(b, BookingStatus.Requested);
        b.CaregiverId = caregiverId;
        b.Status = BookingStatus.Accepted;
        await db.SaveChangesAsync();
        return await GetAsync(bookingId);
    }

    public async Task<Booking> ReleaseAsync(int bookingId, int caregiverId)
    {
        var b = await OwnedByCaregiver(bookingId, caregiverId);
        Require(b, BookingStatus.Accepted);
        b.CaregiverId = null;
        b.Caregiver = null;
        b.Status = BookingStatus.Requested;
        await db.SaveChangesAsync();
        return await GetAsync(bookingId);
    }

    public async Task<Booking> StartAsync(int bookingId, int caregiverId)
    {
        var b = await OwnedByCaregiver(bookingId, caregiverId);
        Require(b, BookingStatus.Accepted);
        b.Status = BookingStatus.InProgress;
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<Booking> CompleteAsync(int bookingId, int caregiverId)
    {
        var b = await OwnedByCaregiver(bookingId, caregiverId);
        Require(b, BookingStatus.InProgress);
        b.Status = BookingStatus.Completed;
        b.CompletedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<Booking> CancelAsync(int bookingId, int userId, UserRole role)
    {
        var b = await GetAsync(bookingId);
        if (role != UserRole.Admin && b.ElderId != userId) throw new BookingException("Not your booking", 403);
        Require(b, BookingStatus.Requested, BookingStatus.Accepted);
        b.Status = BookingStatus.Cancelled;
        await db.SaveChangesAsync();
        return b;
    }

    public async Task<Booking> RateAsync(int bookingId, int elderId, RateBookingRequest req)
    {
        var b = await GetAsync(bookingId);
        if (b.ElderId != elderId) throw new BookingException("Not your booking", 403);
        Require(b, BookingStatus.Completed);
        if (b.Rating.HasValue) throw new BookingException("This booking has already been rated");
        b.Rating = req.Rating;
        b.Review = req.Review?.Trim() ?? "";
        await db.SaveChangesAsync();
        return b;
    }

    private async Task<Booking> OwnedByCaregiver(int bookingId, int caregiverId)
    {
        var b = await GetAsync(bookingId);
        if (b.CaregiverId != caregiverId) throw new BookingException("This booking is not assigned to you", 403);
        return b;
    }

    private static void Require(Booking b, params BookingStatus[] allowed)
    {
        if (!allowed.Contains(b.Status))
            throw new BookingException($"Booking is {b.Status}; this action needs it to be {string.Join(" or ", allowed)}");
    }
}
