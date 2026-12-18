using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-019: a Family user manages elders (e.g. parents in India) who have no login of their own.
/// Every method takes the family user id from the JWT and only ever touches elders with ManagedByUserId = that id;
/// anything else is reported as "not found" (404) so other families' elders can't even be detected.
/// </summary>
public class FamilyService(AppDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private async Task<User> FamilyAsync(int familyUserId) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == familyUserId && u.Role == UserRole.Family)
        ?? throw new BookingException("Only family accounts can do this", 403);

    public async Task<List<User>> ListEldersAsync(int familyUserId)
    {
        await FamilyAsync(familyUserId);
        return await db.Users.AsNoTracking().Where(u => u.ManagedByUserId == familyUserId && u.Role == UserRole.Elder)
            .OrderBy(u => u.FullName).ToListAsync();
    }

    /// <summary>The managed elder, only if it belongs to this family user (else 404).</summary>
    public async Task<User> GetElderAsync(int familyUserId, int elderId) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder && u.ManagedByUserId == familyUserId)
        ?? throw new BookingException("Elder not found", 404);

    public async Task<User> AddElderAsync(int familyUserId, UpsertManagedElderRequest req)
    {
        var family = await FamilyAsync(familyUserId);
        var elder = new User
        {
            Role = UserRole.Elder, ManagedByUserId = familyUserId, CreatedAt = Now,
            Email = "", PasswordHash = "", // no login (a login for the parent is a separate, future change)
        };
        Apply(elder, req, family);
        db.Users.Add(elder);
        await db.SaveChangesAsync();
        return await GetElderAsync(familyUserId, elder.Id);
    }

    public async Task<User> UpdateElderAsync(int familyUserId, int elderId, UpsertManagedElderRequest req)
    {
        var family = await FamilyAsync(familyUserId);
        var elder = await db.Users.FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder && u.ManagedByUserId == familyUserId)
                    ?? throw new BookingException("Elder not found", 404);
        Apply(elder, req, family);
        await db.SaveChangesAsync();
        db.Entry(elder).State = EntityState.Detached;
        return await GetElderAsync(familyUserId, elderId);
    }

    private void Apply(User elder, UpsertManagedElderRequest req, User family)
    {
        var country = req.Country ?? throw new BookingException("Please choose India or UAE");
        if (!Enum.IsDefined(country)) throw new BookingException("Please choose India or UAE");
        var address = AddressRules.Normalize(country, req.AddressLine, req.Locality, req.City, req.Pincode);
        elder.FullName = req.FullName.Trim();
        elder.Phone = PhoneRules.TryNormalize(req.Phone, country, out var phone)
            ? phone : throw new BookingException("Their phone: " + PhoneRules.MessageFor(country)); // CR-038
        elder.Country = country;
        (elder.AddressLine, elder.Locality, elder.City, elder.Pincode) = (address.AddressLine, address.Locality, address.City, address.Pincode);
        // CR-038 review: "the family member is the contact" only when asked (UseFamilyAsContact); new details replace the
        // contact; nothing in the request leaves it unchanged — except for a new parent, who gets the family member.
        var isNew = elder.Id == 0;
        if (req.UseFamilyAsContact) UseFamily(elder, family, explicitChoice: true);
        else if (!EmergencyContactRules.IsEmpty(req.EmergencyContactDetails)) EmergencyContactRules.Apply(elder, req.EmergencyContactDetails, family.Id, Now);
        else if (isNew) UseFamily(elder, family, explicitChoice: false);
        elder.CareNotes = req.CareNotes?.Trim() ?? "";
    }

    /// <summary>
    /// The family member as the contact. If their own (old-format) phone can't be read: when they chose it, a clear 400
    /// so they enter someone's details; when it was only the default for a new parent, the contact stays empty.
    /// </summary>
    private void UseFamily(User elder, User family, bool explicitChoice)
    {
        if (!EmergencyContactRules.DefaultToFamily(elder, family, Now) && explicitChoice)
            throw new BookingException(EmergencyContactRules.FamilyPhoneUnusableMessage);
    }

    /// <summary>CR-038: the parent's emergency contact (family member who manages them only).</summary>
    public async Task<User> SetEmergencyContactAsync(int familyUserId, int elderId, EmergencyContactRequest req)
    {
        var family = await FamilyAsync(familyUserId);
        var elder = await db.Users.FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder && u.ManagedByUserId == familyUserId)
                    ?? throw new BookingException("Elder not found", 404);
        if (req.UseFamilyAsContact) UseFamily(elder, family, explicitChoice: true);
        else EmergencyContactRules.Apply(elder, req, family.Id, Now); // empty details = 400 (use UseFamilyAsContact to reset)
        await db.SaveChangesAsync();
        return elder;
    }

    /// <summary>SOS on behalf of a managed elder (they can't log in to press the button themselves).</summary>
    public async Task<SosAlert> RaiseSosAsync(int familyUserId, int elderId, string? message)
    {
        var elder = await GetElderAsync(familyUserId, elderId);
        var alert = new SosAlert
        {
            ElderId = elder.Id, RaisedByUserId = familyUserId, CreatedAt = Now,
            Message = string.IsNullOrWhiteSpace(message) ? "Family member raised an SOS for their parent" : message.Trim(),
        };
        db.SosAlerts.Add(alert);
        await db.SaveChangesAsync();
        db.Entry(alert).State = EntityState.Detached;
        return await db.SosAlerts.AsNoTracking().Include(a => a.Elder).Include(a => a.RaisedBy).FirstAsync(a => a.Id == alert.Id);
    }
}
