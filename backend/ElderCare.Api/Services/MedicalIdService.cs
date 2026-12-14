using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-029: Medical ID — sensitive health data. Never logged, never put in URLs (only ids are).
/// Who can see it: the elder, their managing family member, admins, and the caregiver assigned to an Accepted or
/// InProgress booking (the CR-002 contact-details rule). Never in open-job views. Only the elder or their managing
/// family member can edit it. Access checks are done by the callers (controllers) with the ids from the JWT.
/// </summary>
public class MedicalIdService(AppDbContext db, TimeProvider clock)
{
    public static readonly MedicalIdDto Empty = new(nameof(BloodGroup.Unknown), "", "", "", "", "", "", "", "", null);

    public async Task<MedicalIdDto> GetAsync(int elderId) =>
        (await db.MedicalInfos.AsNoTracking().FirstOrDefaultAsync(m => m.ElderId == elderId))?.ToDto() ?? Empty;

    public async Task<Dictionary<int, MedicalIdDto>> GetManyAsync(IEnumerable<int> elderIds)
    {
        var ids = elderIds.Distinct().ToList();
        return (await db.MedicalInfos.AsNoTracking().Where(m => ids.Contains(m.ElderId)).ToListAsync())
            .ToDictionary(m => m.ElderId, m => m.ToDto());
    }

    public async Task<MedicalIdDto> UpsertAsync(int elderId, UpsertMedicalIdRequest req)
    {
        if (!await db.Users.AnyAsync(u => u.Id == elderId && u.Role == UserRole.Elder)) throw new BookingException("Elder not found", 404);
        if (req.BloodGroup is { } bg && !Enum.IsDefined(bg)) throw new BookingException("Please choose a blood group from the list");
        var m = await db.MedicalInfos.FirstOrDefaultAsync(x => x.ElderId == elderId);
        if (m is null)
        {
            db.MedicalInfos.Add(m = new MedicalInfo { ElderId = elderId });
            Apply(m, req);
            try
            {
                await db.SaveChangesAsync();
                return m.ToDto();
            }
            catch (DbUpdateException)
            {
                // Batch A review: two first saves at the same moment (e.g. elder and family member). The unique index on
                // ElderId kept the other one; this save becomes an update of that row (last save wins, as for any edit).
                db.Entry(m).State = EntityState.Detached;
                m = await db.MedicalInfos.FirstAsync(x => x.ElderId == elderId);
            }
        }
        Apply(m, req);
        await db.SaveChangesAsync();
        return m.ToDto();
    }

    private void Apply(MedicalInfo m, UpsertMedicalIdRequest req)
    {
        m.BloodGroup = req.BloodGroup ?? BloodGroup.Unknown;
        m.Allergies = Clean(req.Allergies);
        m.Conditions = Clean(req.Conditions);
        m.Medicines = Clean(req.Medicines);
        m.DoctorName = Clean(req.DoctorName);
        m.DoctorPhone = Clean(req.DoctorPhone);
        m.InsuranceProvider = Clean(req.InsuranceProvider);
        m.InsurancePolicyNumber = Clean(req.InsurancePolicyNumber);
        m.Notes = Clean(req.Notes);
        m.UpdatedAt = clock.GetUtcNow().UtcDateTime;
    }

    private static string Clean(string? s) => s?.Trim() ?? "";
}
