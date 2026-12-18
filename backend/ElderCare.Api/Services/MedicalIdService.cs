using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-029: Medical ID — sensitive health data. Never logged, never put in URLs (only ids are).
/// Who can see it: the elder, their managing family member, admins, and the caregiver assigned to an Accepted or
/// InProgress booking, on the visit day only and without the doctor's phone or insurance (CR-050). Never in open-job views. Only the elder or their managing
/// family member can edit it. Access checks are done by the callers (controllers) with the ids from the JWT.
/// </summary>
public class MedicalIdService(AppDbContext db, TimeProvider clock)
{
    public static readonly MedicalIdDto Empty = new(nameof(BloodGroup.Unknown), "", "", "", "", "", "", "", "", null);

    /// <remarks>
    /// CR-030: the structured, active medicines are added as <c>Schedule</c>, so everyone who may see the Medical ID sees
    /// them too. The CR-029 free-text "medicines" field is kept as it is (not filled in automatically): it may hold things
    /// the structured list doesn't, and the two are shown side by side.
    /// </remarks>
    public async Task<MedicalIdDto> GetAsync(int elderId) =>
        ((await db.MedicalInfos.AsNoTracking().FirstOrDefaultAsync(m => m.ElderId == elderId))?.ToDto() ?? Empty)
            with { Schedule = (await SchedulesAsync([elderId])).GetValueOrDefault(elderId, []) };

    /// <summary>
    /// CR-050: the caregiver's view: only on the visit day (the booking's local calendar day, CR-024), and never the doctor's
    /// phone or the insurance details. Amendment: a visit already InProgress stays open past local midnight. Callers have already checked that the caregiver is assigned and the booking is active.
    /// </summary>
    public static bool CaregiverVisitOpen(Booking b, DateTime nowUtc) =>
        b.Status == BookingStatus.InProgress
        || CareCalendar.LocalDateKey(b.Country, b.ScheduledAt) == CareCalendar.LocalDateKey(b.Country, nowUtc);

    public async Task<CaregiverMedicalIdDto> GetForCaregiverAsync(Booking b)
    {
        if (!CaregiverVisitOpen(b, clock.GetUtcNow().UtcDateTime))
            throw new BookingException("You can see the Medical ID only on the day of your visit", 403);
        var m = await GetAsync(b.ElderId);
        return new(m.BloodGroup, m.Allergies, m.Conditions, m.Medicines, m.DoctorName, m.Notes, m.UpdatedAt, m.Schedule);
    }

    public async Task<Dictionary<int, MedicalIdDto>> GetManyAsync(IEnumerable<int> elderIds)
    {
        var ids = elderIds.Distinct().ToList();
        var schedules = await SchedulesAsync(ids);
        var infos = (await db.MedicalInfos.AsNoTracking().Where(m => ids.Contains(m.ElderId)).ToListAsync()).ToDictionary(m => m.ElderId);
        return ids.ToDictionary(id => id, id => (infos.TryGetValue(id, out var m) ? m.ToDto() : Empty)
            with { Schedule = schedules.GetValueOrDefault(id, []) });
    }

    private async Task<Dictionary<int, List<MedicineDto>>> SchedulesAsync(List<int> elderIds) =>
        (await db.Medicines.AsNoTracking().Where(m => elderIds.Contains(m.ElderId) && m.Active).OrderBy(m => m.Name).ToListAsync())
            .GroupBy(m => m.ElderId).ToDictionary(g => g.Key, g => g.Select(MedicineService.ToDto).ToList());

    public async Task<MedicalIdDto> UpsertAsync(int elderId, UpsertMedicalIdRequest req)
    {
        var country = await db.Users.Where(u => u.Id == elderId && u.Role == UserRole.Elder).Select(u => (Country?)u.Country).FirstOrDefaultAsync()
                      ?? throw new BookingException("Elder not found", 404);
        if (req.BloodGroup is { } bg && !Enum.IsDefined(bg)) throw new BookingException("Please choose a blood group from the list");
        // CR-038: the doctor's number in international form, by the elder's country; landlines allowed (clinics).
        if (!string.IsNullOrWhiteSpace(req.DoctorPhone))
            req = req with { DoctorPhone = PhoneRules.TryNormalize(req.DoctorPhone, country, out var doc, PhoneKind.Any)
                ? doc : throw new BookingException("Doctor's phone: " + PhoneRules.MessageFor(country, PhoneKind.Any)) };
        var m = await db.MedicalInfos.FirstOrDefaultAsync(x => x.ElderId == elderId);
        if (m is null)
        {
            db.MedicalInfos.Add(m = new MedicalInfo { ElderId = elderId });
            Apply(m, req);
            try
            {
                await db.SaveChangesAsync();
                return await GetAsync(elderId); // CR-030: includes the structured medicines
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
        return await GetAsync(elderId);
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
