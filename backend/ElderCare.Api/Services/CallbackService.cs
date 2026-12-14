using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-028: "Please call me". The team phones the requester (an elder, or a family member — optionally about one of
/// their parents). One open request per requester: asking again returns the open one instead of a duplicate.
/// </summary>
public class CallbackService(AppDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private IQueryable<CallbackRequest> WithPeople() =>
        db.CallbackRequests.AsNoTracking().Include(c => c.RequestedBy).Include(c => c.Elder);

    public async Task<CallbackDto> CreateAsync(int userId, UserRole role, CreateCallbackRequest req)
    {
        if (role is not (UserRole.Elder or UserRole.Family))
            throw new BookingException("Only elders and family members can ask for a call", 403);
        if (req.ElderId is int elderId)
        {
            if (role != UserRole.Family) throw new BookingException("Only family accounts can ask about a parent", 400);
            if (!await db.Users.AnyAsync(u => u.Id == elderId && u.Role == UserRole.Elder && u.ManagedByUserId == userId))
                throw new BookingException("Elder not found", 404);
        }
        var open = await WithPeople().FirstOrDefaultAsync(c => c.RequestedByUserId == userId && c.DoneAt == null);
        if (open is not null) return ToDto(open, alreadyOpen: true);

        var request = new CallbackRequest
            { RequestedByUserId = userId, ElderId = req.ElderId, Reason = req.Reason ?? CallbackReason.Other, CreatedAt = Now };
        db.CallbackRequests.Add(request);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // Two taps at the same moment: the unique index kept one; return it.
            db.Entry(request).State = EntityState.Detached;
            return ToDto(await WithPeople().FirstAsync(c => c.RequestedByUserId == userId && c.DoneAt == null), alreadyOpen: true);
        }
        db.Entry(request).State = EntityState.Detached;
        return ToDto(await WithPeople().FirstAsync(c => c.Id == request.Id), alreadyOpen: false);
    }

    public async Task<CallbackDto?> OpenForAsync(int userId) =>
        await WithPeople().FirstOrDefaultAsync(c => c.RequestedByUserId == userId && c.DoneAt == null) is { } c ? ToDto(c, true) : null;

    public async Task<List<CallbackDto>> ListAsync(bool openOnly) =>
        (await WithPeople().Where(c => !openOnly || c.DoneAt == null).OrderByDescending(c => c.CreatedAt).ToListAsync())
            .Select(c => ToDto(c, false)).ToList();

    public async Task<CallbackDto> DoneAsync(int id, int adminId)
    {
        var now = Now;
        var rows = await db.CallbackRequests.Where(c => c.Id == id && c.DoneAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.DoneAt, now).SetProperty(c => c.DoneByUserId, adminId));
        var c = await WithPeople().FirstOrDefaultAsync(x => x.Id == id) ?? throw new BookingException("Call-back request not found", 404);
        if (rows == 0) throw new BookingException("This call-back request is already done", 409);
        return ToDto(c, false);
    }

    private static CallbackDto ToDto(CallbackRequest c, bool alreadyOpen) => new(c.Id, c.Reason.ToString(), c.CreatedAt, c.DoneAt,
        c.RequestedByUserId, c.RequestedBy?.FullName ?? "", c.RequestedBy?.Phone ?? "", c.RequestedBy?.Role.ToString() ?? "",
        (c.Elder ?? c.RequestedBy)?.Country.ToString() ?? "", c.ElderId, c.Elder?.FullName, alreadyOpen);
}

/// <summary>CR-028: support contact settings. WhatsApp numbers per country in E.164 (e.g. +919800000000), validated at startup.</summary>
public record SupportSettings(string CallbackPromise, Dictionary<string, string> WhatsApp)
{
    public const string DefaultPromise = "Our team will call you within 30 minutes.";

    public static SupportSettings From(IConfiguration config)
    {
        var section = config.GetSection("Support");
        var promise = section["CallbackPromise"];
        var numbers = new Dictionary<string, string>();
        foreach (var country in Enum.GetNames<Country>())
        {
            var raw = section[$"WhatsAppNumber:{country}"]?.Trim();
            if (string.IsNullOrEmpty(raw)) continue;
            if (!System.Text.RegularExpressions.Regex.IsMatch(raw, @"^\+[1-9]\d{6,14}$"))
                throw new InvalidOperationException($"Support:WhatsAppNumber:{country} must be in E.164 form, e.g. +919800000000 (got '{raw}').");
            numbers[country] = raw[1..]; // wa.me links take the digits only
        }
        return new SupportSettings(string.IsNullOrWhiteSpace(promise) ? DefaultPromise : promise.Trim(), numbers);
    }
}
