using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>CR-038: an elder reads and changes their own emergency contact (families use FamilyService).</summary>
public class EmergencyContactService(AppDbContext db, TimeProvider clock)
{
    public static EmergencyContactResponse ToResponse(User u) => new(EmergencyContactRules.ToDto(u), EmergencyContactRules.Display(u));

    public async Task<EmergencyContactResponse> GetAsync(int elderId) =>
        ToResponse(await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
                   ?? throw new BookingException("Elder not found", 404));

    /// <summary>The elder's own contact: name, relationship and phone are required (it can't be removed, only changed).</summary>
    public async Task<EmergencyContactResponse> SetForSelfAsync(int elderId, EmergencyContactRequest req)
    {
        var elder = await db.Users.FirstOrDefaultAsync(u => u.Id == elderId && u.Role == UserRole.Elder)
                    ?? throw new BookingException("Elder not found", 404);
        EmergencyContactRules.Apply(elder, req, elderId, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return ToResponse(elder);
    }
}
