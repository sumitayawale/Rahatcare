using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>Thrown for business-rule violations; mapped to HTTP 400/403/404/409 by the controllers.</summary>
public class BookingException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>Result of verifying or revoking a caregiver (CR-004).</summary>
public record CaregiverVerificationResult(User Caregiver, int ReturnedToOpen, int InProgress);

/// <summary>
/// Booking lifecycle: Requested -> Accepted -> InProgress -> Completed.
/// Elders may cancel while Requested/Accepted; a caregiver may release an Accepted booking back to Requested.
/// CR-003: every state change is a single conditional UPDATE (status + owner in the WHERE clause), so two
/// concurrent requests can never both win, and a stale read can never overwrite a newer state.
/// Reads are no-tracking so each call sees the current database state.
/// </summary>
/// <summary>CR-032: Booking:PreferredCaregiverHoldMinutes — how long a job is held for the caregiver the elder asked for (default 120).</summary>
public record BookingSettings(int PreferredCaregiverHoldMinutes)
{
    public const int DefaultHoldMinutes = 120;
    /// <summary>The hold ends at least this long before the visit, so a soon visit still finds a caregiver in time.</summary>
    public const int HoldEndsBeforeVisitMinutes = 60;

    public static BookingSettings From(IConfiguration config)
    {
        var minutes = config.GetValue("Booking:PreferredCaregiverHoldMinutes", DefaultHoldMinutes);
        if (minutes is < 0 or > 7 * 24 * 60) throw new InvalidOperationException("Booking:PreferredCaregiverHoldMinutes must be between 0 and 10080.");
        return new BookingSettings(minutes);
    }
}

public class BookingService(AppDbContext db, TimeProvider clock, BookingSettings? settings = null)
{
    private readonly BookingSettings _settings = settings ?? new BookingSettings(BookingSettings.DefaultHoldMinutes);

    public const int StartWindowMinutes = 30;   // CR-005
    public const int MaxDaysAhead = 90;         // CR-006
    public const string AlreadyAccepted = "Another caregiver has already accepted this job";
    public const string ChangedMeanwhile = "This booking was just changed by someone else. Please refresh and try again.";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<Booking> WithDetails() =>
        db.Bookings.AsNoTracking().Include(b => b.Service).Include(b => b.Elder).Include(b => b.Caregiver).Include(b => b.PreferredCaregiver);

    /// <param name="bookedByUserId">CR-019: the family member booking on behalf of a managed elder (null = the elder).</param>
    public async Task<Booking> CreateAsync(int elderId, CreateBookingRequest req, int? bookedByUserId = null)
    {
        var elder = await db.Users.FindAsync(elderId) ?? throw new BookingException("User not found", 404);
        if (elder.Role != UserRole.Elder) throw new BookingException("Only elders (or their family accounts) can book services", 403);
        var service = await db.Services.FirstOrDefaultAsync(s => s.Id == req.ServiceId && s.IsActive)
                      ?? throw new BookingException("Service not found", 404);

        // CR-006: never guess the time zone.
        var when = req.ScheduledAt.Kind switch
        {
            DateTimeKind.Utc => req.ScheduledAt,
            DateTimeKind.Local => req.ScheduledAt.ToUniversalTime(),
            _ => throw new BookingException("Please include a time zone with the booking time"),
        };
        if (when < Now.AddMinutes(30))
            throw new BookingException("Please choose a time at least 30 minutes from now");
        if (when > Now.AddDays(MaxDaysAhead))
            throw new BookingException($"Bookings can be made up to {MaxDaysAhead} days ahead");

        // CR-013: either all address parts are given, or none (then the elder's profile address is used).
        // CR-018: the visit is in the elder's country; PIN code rules follow that country.
        var address = AddressRules.IsEmpty(req.AddressLine, req.Locality, req.City)
            ? AddressRules.Normalize(elder.Country, elder.AddressLine, elder.Locality, elder.City, elder.Pincode)
            : AddressRules.Normalize(elder.Country, req.AddressLine, req.Locality, req.City, req.Pincode);

        // CR-019: the allowance check and the insert run in one serializable transaction, so two bookings made
        // at the same moment can't both take the last included visit of the month.
        // CR-032: women-only (default: the elder's saved preference) and "Ask <name> first".
        var womenOnly = req.WomenOnly ?? elder.PrefersWomenCaregivers;
        DateTime? holdUntil = null;
        if (req.PreferredCaregiverId is int preferredId)
        {
            if (!await db.Bookings.AnyAsync(x => x.ElderId == elderId && x.CaregiverId == preferredId && x.Status == BookingStatus.Completed))
                throw new BookingException("You can ask first only for a caregiver who has visited before");
            var preferred = await db.Users.AsNoTracking().FirstAsync(u => u.Id == preferredId);
            if (!preferred.SkillList.Contains(service.Category))
                throw new BookingException($"{preferred.FullName} doesn't offer this service. Please choose “Anyone available”.");
            if (womenOnly && preferred.Gender != CaregiverGender.Female)
                throw new BookingException("This caregiver can't take a “women caregivers only” visit. Please choose another option.");
            // Held for the preferred caregiver for the configured time, but ending at least an hour before the visit, so
            // a visit booked for soon is opened to everyone in time. No hold at all if that moment has already passed.
            var hold = new[] { Now.AddMinutes(_settings.PreferredCaregiverHoldMinutes), when.AddMinutes(-BookingSettings.HoldEndsBeforeVisitMinutes) }.Min();
            holdUntil = hold > Now ? hold : null;
        }

        // CR-043: on PostgreSQL a SERIALIZABLE transaction that collides with another is refused (40001) and must run
        // again — DbRetry does that, so the allowance check is re-done on fresh data. (SQLite simply serialises writers.)
        var id = await DbRetry.RunAsync(db, async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var cover = await CarePlanService.FindCoverAsync(db, elder, service.Id, when);

            var booking = new Booking
            {
                ElderId = elderId, ServiceOfferingId = service.Id, ScheduledAt = when, BookedByUserId = bookedByUserId,
                // CR-018: snapshot price and currency so later price changes don't alter this booking.
                // CR-019 review: a plan visit keeps its normal value (what the caregiver's share is based on); CoveredByPlan
                // tells the family it is "Included in plan" (no charge to them).
                Country = elder.Country,
                Price = Money.PriceFor(service, elder.Country),
                Currency = Money.CurrencyFor(elder.Country),
                CoveredByPlan = cover is not null, PlanSubscriptionId = cover?.Id,
                AddressLine = address.AddressLine, Locality = address.Locality, City = address.City, Pincode = address.Pincode,
                Notes = string.IsNullOrWhiteSpace(req.Notes) ? elder.CareNotes : req.Notes.Trim(), CreatedAt = Now,
                WomenOnly = womenOnly, PreferredCaregiverId = req.PreferredCaregiverId, PreferredHoldUntil = holdUntil,
            };
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            db.Entry(booking).State = EntityState.Detached;
            return booking.Id;
        });
        return await GetAsync(id);
    }

    public async Task<Booking> GetAsync(int id) =>
        await WithDetails().FirstOrDefaultAsync(b => b.Id == id) ?? throw new BookingException("Booking not found", 404);

    public async Task<List<Booking>> ForUserAsync(int userId, UserRole role) => role switch
    {
        UserRole.Elder => await WithDetails().Where(b => b.ElderId == userId).OrderByDescending(b => b.ScheduledAt).ToListAsync(),
        UserRole.Caregiver => await WithDetails().Where(b => b.CaregiverId == userId).OrderBy(b => b.ScheduledAt).ToListAsync(),
        UserRole.Admin => await WithDetails().OrderByDescending(b => b.CreatedAt).ToListAsync(),
        // CR-019: a family member sees the bookings of the elders they manage, and nothing else.
        UserRole.Family => await WithDetails().Where(b => b.Elder!.ManagedByUserId == userId).OrderByDescending(b => b.ScheduledAt).ToListAsync(),
        _ => throw new BookingException("Your account does not have access to bookings", 403), // CR-001: never fall through to admin view
    };

    /// <summary>Open requests matching the caregiver's skills. CR-002: verified caregivers only.</summary>
    public async Task<List<Booking>> OpenForCaregiverAsync(int caregiverId)
    {
        var cg = await VerifiedCaregiver(caregiverId);
        var skills = cg.SkillList.ToList();
        var isFemale = cg.Gender == CaregiverGender.Female;
        var now = Now;
        return await WithDetails()
            .Where(b => b.Status == BookingStatus.Requested && b.CaregiverId == null && skills.Contains(b.Service!.Category)
                        && b.Country == cg.Country) // CR-018: only jobs in the caregiver's own country
            .Where(b => !b.WomenOnly || isFemale) // CR-032
            .Where(OpenTo(caregiverId, now))
            .OrderBy(b => b.ScheduledAt).ToListAsync();
    }

    public async Task<Booking> AcceptAsync(int bookingId, int caregiverId)
    {
        var cg = await VerifiedCaregiver(caregiverId);
        var b = await GetAsync(bookingId);
        if (!cg.SkillList.Contains(b.Service!.Category)) throw new BookingException("This service is not in your skills", 403);
        if (b.Country != cg.Country) throw new BookingException("This job is in another country", 403); // CR-018
        // CR-032
        if (b.WomenOnly && cg.Gender != CaregiverGender.Female) throw new BookingException("This visit is for women caregivers only", 403);
        var now = Now;
        if (await db.Bookings.Where(x => x.Id == bookingId).AnyAsync(HeldForSomeoneElse(caregiverId, now)))
            throw new BookingException("This visit is offered first to the caregiver the elder asked for. Please check again later.", 403);
        if (b.Status is BookingStatus.Accepted or BookingStatus.InProgress or BookingStatus.Completed)
            throw new BookingException(AlreadyAccepted, 409);
        Require(b, BookingStatus.Requested);

        // CR-003: atomic claim. Only one caregiver can turn Requested+unassigned into Accepted.
        // CR-004: the caregiver must still be verified at the moment of the update (a revoke may land after the check above).
        var rows = await db.Bookings
            .Where(x => x.Id == bookingId && x.Status == BookingStatus.Requested && x.CaregiverId == null)
            .Where(IsVerifiedCaregiver(caregiverId))
            // CR-032 (batch C review): hold and women-only are re-checked in the same UPDATE, so a gender change or a new
            // hold landing after the checks above can't slip through.
            .Where(OpenTo(caregiverId, now))
            .Where(x => !x.WomenOnly || db.Users.Any(u => u.Id == caregiverId && u.Gender == CaregiverGender.Female))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CaregiverId, caregiverId).SetProperty(x => x.Status, BookingStatus.Accepted));
        if (rows == 0)
        {
            // Work out why from a fresh read: 403 for a rule that excludes this caregiver, 409 if someone else got it.
            var me = await VerifiedCaregiver(caregiverId); // 403 if revoked meanwhile
            var fresh = await db.Bookings.AsNoTracking().FirstAsync(x => x.Id == bookingId);
            if (fresh.Status == BookingStatus.Requested && fresh.CaregiverId == null)
            {
                if (fresh.WomenOnly && me.Gender != CaregiverGender.Female) throw new BookingException("This visit is for women caregivers only", 403);
                if (await db.Bookings.Where(x => x.Id == bookingId).AnyAsync(HeldForSomeoneElse(caregiverId, now)))
                    throw new BookingException("This visit is offered first to the caregiver the elder asked for. Please check again later.", 403);
            }
            throw new BookingException(AlreadyAccepted, 409);
        }
        return await GetAsync(bookingId);
    }

    public async Task<Booking> ReleaseAsync(int bookingId, int caregiverId)
    {
        var b = await OwnedByCaregiver(bookingId, caregiverId);
        Require(b, BookingStatus.Accepted);
        // CR-032: if the caregiver the elder asked for gives the job back, it is no longer held for them.
        await Transition(x => x.Id == bookingId && x.CaregiverId == caregiverId && x.Status == BookingStatus.Accepted,
            s => s.SetProperty(x => x.CaregiverId, (int?)null).SetProperty(x => x.Status, BookingStatus.Requested)
                .SetProperty(x => x.PreferredHoldUntil, x => x.PreferredCaregiverId == caregiverId ? null : x.PreferredHoldUntil),
            verifiedCaregiverId: caregiverId);
        return await GetAsync(bookingId);
    }

    /// <summary>
    /// CR-032: the job is still held for another (preferred) caregiver: the hold hasn't ended and that caregiver is still
    /// verified (a revoked / unverified preferred caregiver doesn't hold anything).
    /// </summary>
    private System.Linq.Expressions.Expression<Func<Booking, bool>> HeldForSomeoneElse(int caregiverId, DateTime now) =>
        b => b.PreferredCaregiverId != null && b.PreferredCaregiverId != caregiverId && b.PreferredHoldUntil != null && b.PreferredHoldUntil > now
             && db.Users.Any(u => u.Id == b.PreferredCaregiverId && u.IsVerified && u.Role == UserRole.Caregiver);

    /// <summary>The opposite of <see cref="HeldForSomeoneElse"/>: not held, held for this caregiver, or the hold has lapsed.</summary>
    private System.Linq.Expressions.Expression<Func<Booking, bool>> OpenTo(int caregiverId, DateTime now) =>
        b => b.PreferredCaregiverId == null || b.PreferredCaregiverId == caregiverId || b.PreferredHoldUntil == null || b.PreferredHoldUntil <= now
             || !db.Users.Any(u => u.Id == b.PreferredCaregiverId && u.IsVerified && u.Role == UserRole.Caregiver);

    public async Task<Booking> StartAsync(int bookingId, int caregiverId)
    {
        var b = await OwnedByCaregiver(bookingId, caregiverId);
        Require(b, BookingStatus.Accepted);
        // CR-005: a visit can be started only from 30 minutes before the scheduled time.
        var opensAt = EarliestStart(b);
        if (Now < opensAt)
            // CR-014: in the visit's local time (the booking's country), with the zone label.
            throw new BookingException($"You can start this visit from {CareCalendar.FormatLocal(b.Country, opensAt)} ({StartWindowMinutes} minutes before the scheduled time)");
        await Transition(x => x.Id == bookingId && x.CaregiverId == caregiverId && x.Status == BookingStatus.Accepted,
            s => s.SetProperty(x => x.Status, BookingStatus.InProgress), verifiedCaregiverId: caregiverId);
        return await GetAsync(bookingId);
    }

    public static DateTime EarliestStart(Booking b) => b.ScheduledAt.AddMinutes(-StartWindowMinutes);

    public async Task<Booking> CompleteAsync(int bookingId, int caregiverId)
    {
        var b = await OwnedByCaregiver(bookingId, caregiverId);
        Require(b, BookingStatus.InProgress);
        var now = Now;
        await Transition(x => x.Id == bookingId && x.CaregiverId == caregiverId && x.Status == BookingStatus.InProgress,
            s => s.SetProperty(x => x.Status, BookingStatus.Completed).SetProperty(x => x.CompletedAt, now), verifiedCaregiverId: caregiverId);
        return await GetAsync(bookingId);
    }

    public async Task<Booking> CancelAsync(int bookingId, int userId, UserRole role)
    {
        var b = await GetAsync(bookingId);
        if (!MayActForElder(b, userId, role) && role != UserRole.Admin) throw new BookingException("Not your booking", 403);
        Require(b, BookingStatus.Requested, BookingStatus.Accepted);
        // CR-002: clearing the caregiver removes their access to the booking and the elder's details.
        // CR-003: only cancels if still Requested/Accepted; the owner check is repeated in the WHERE clause.
        // CR-019: a cancelled plan visit no longer counts towards the month's allowance.
        var isAdmin = role == UserRole.Admin;
        var isFamily = role == UserRole.Family;
        var isElder = role == UserRole.Elder;
        await Transition(x => x.Id == bookingId
                              && (isAdmin || (isElder && x.ElderId == userId)
                                  || (isFamily && db.Users.Any(u => u.Id == x.ElderId && u.ManagedByUserId == userId)))
                              && (x.Status == BookingStatus.Requested || x.Status == BookingStatus.Accepted),
            // CR-016: keep the assigned caregiver's name (the SET reads the row as it was before this UPDATE).
            s => s.SetProperty(x => x.Status, BookingStatus.Cancelled).SetProperty(x => x.CaregiverId, (int?)null)
                .SetProperty(x => x.CancelledCaregiverName,
                    x => db.Users.Where(u => u.Id == x.CaregiverId).Select(u => u.FullName).FirstOrDefault() ?? ""));
        return await GetAsync(bookingId);
    }

    /// <summary>The elder themselves, or (CR-019) the family member who manages the elder.</summary>
    private static bool MayActForElder(Booking b, int userId, UserRole role) => role switch
    {
        UserRole.Elder => b.ElderId == userId,
        UserRole.Family => b.Elder?.ManagedByUserId == userId,
        _ => false,
    };

    public async Task<Booking> RateAsync(int bookingId, int userId, RateBookingRequest req, UserRole role = UserRole.Elder)
    {
        var b = await GetAsync(bookingId);
        if (!MayActForElder(b, userId, role)) throw new BookingException("Not your booking", 403);
        var elderId = b.ElderId;
        Require(b, BookingStatus.Completed);
        if (b.Rating.HasValue) throw new BookingException("This booking has already been rated");
        var review = req.Review?.Trim() ?? "";
        var rows = await db.Bookings
            .Where(x => x.Id == bookingId && x.ElderId == elderId && x.Status == BookingStatus.Completed && x.Rating == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Rating, req.Rating).SetProperty(x => x.Review, review));
        if (rows == 0) throw new BookingException("This booking has already been rated");
        return await GetAsync(bookingId);
    }

    /// <summary>
    /// CR-004: verify or revoke a caregiver. Revoking returns their Accepted bookings to the open pool in the
    /// same transaction; InProgress visits are left alone but counted so operations can follow up.
    /// </summary>
    public async Task<CaregiverVerificationResult> SetCaregiverVerifiedAsync(int caregiverId, bool verified)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var u = await db.Users.FirstOrDefaultAsync(x => x.Id == caregiverId && x.Role == UserRole.Caregiver)
                ?? throw new BookingException("Caregiver not found", 404);
        u.IsVerified = verified;
        // CR-011: revoking ends the caregiver's login at once (same transaction): a new security stamp invalidates their
        // access tokens at the next request, and their refresh tokens are revoked. Verifying doesn't restore old sessions.
        if (!verified) u.SecurityStamp = User.NewSecurityStamp();
        await db.SaveChangesAsync();
        int returned = 0, inProgress = 0;
        if (!verified)
        {
            var now = Now;
            await db.RefreshTokens.Where(t => t.UserId == caregiverId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
            returned = await db.Bookings
                .Where(x => x.CaregiverId == caregiverId && x.Status == BookingStatus.Accepted)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CaregiverId, (int?)null).SetProperty(x => x.Status, BookingStatus.Requested));
            inProgress = await db.Bookings.CountAsync(x => x.CaregiverId == caregiverId && x.Status == BookingStatus.InProgress);
        }
        await tx.CommitAsync();
        return new CaregiverVerificationResult(u, returned, inProgress);
    }

    /// <summary>
    /// Applies a state change as one conditional UPDATE; 0 rows means someone changed the booking first (409).
    /// CR-004: for caregiver actions, the caregiver must still be verified in the same UPDATE; if that is why
    /// nothing changed, the caller gets 403 instead.
    /// </summary>
    private async Task Transition(System.Linq.Expressions.Expression<Func<Booking, bool>> where,
        System.Linq.Expressions.Expression<Func<Microsoft.EntityFrameworkCore.Query.SetPropertyCalls<Booking>, Microsoft.EntityFrameworkCore.Query.SetPropertyCalls<Booking>>> set,
        int? verifiedCaregiverId = null)
    {
        var q = db.Bookings.Where(where);
        if (verifiedCaregiverId is int cgId) q = q.Where(IsVerifiedCaregiver(cgId));
        var rows = await q.ExecuteUpdateAsync(set);
        if (rows > 0) return;
        if (verifiedCaregiverId is int id) await VerifiedCaregiver(id); // 403 if revoked meanwhile
        throw new BookingException(ChangedMeanwhile, 409);
    }

    /// <summary>Translated into the UPDATE's WHERE clause as an EXISTS sub-query.</summary>
    private System.Linq.Expressions.Expression<Func<Booking, bool>> IsVerifiedCaregiver(int caregiverId) =>
        _ => db.Users.Any(u => u.Id == caregiverId && u.IsVerified && u.Role == UserRole.Caregiver);

    private async Task<User> VerifiedCaregiver(int caregiverId)
    {
        var cg = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == caregiverId)
                 ?? throw new BookingException("User not found", 404);
        if (cg.Role != UserRole.Caregiver) throw new BookingException("Only caregivers can do this", 403);
        if (!cg.IsVerified) throw new BookingException("Your profile is awaiting verification by our team", 403);
        return cg;
    }

    /// <summary>CR-004: caregiver actions on a booking require a currently verified caregiver who owns it.</summary>
    private async Task<Booking> OwnedByCaregiver(int bookingId, int caregiverId)
    {
        await VerifiedCaregiver(caregiverId);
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
