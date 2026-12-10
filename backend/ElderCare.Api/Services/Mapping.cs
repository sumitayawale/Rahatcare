using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;

namespace ElderCare.Api.Services;

public static class Mapping
{
    public static UserDto ToDto(this User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role.ToString(), u.Address,
        u.EmergencyContact, u.SkillList.Select(s => s.ToString()).ToList(), u.Bio, u.IsVerified);

    public static ServiceDto ToDto(this ServiceOffering s) =>
        new(s.Id, s.Category.ToString(), s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive);

    public static BookingDto ToDto(this Booking b) => new(b.Id, b.Service!.ToDto(), b.Status.ToString(), b.ScheduledAt,
        b.Address, b.Notes, b.ElderId, b.Elder?.FullName ?? "", b.Elder?.Phone ?? "", b.CaregiverId,
        b.Caregiver?.FullName, b.Caregiver?.Phone, b.Rating, b.Review, b.CreatedAt, b.CompletedAt);

    public static SosDto ToDto(this SosAlert a) => new(a.Id, a.ElderId, a.Elder?.FullName ?? "", a.Elder?.Phone ?? "",
        a.Elder?.Address ?? "", a.Elder?.EmergencyContact ?? "", a.Message, a.Resolved, a.CreatedAt);
}
