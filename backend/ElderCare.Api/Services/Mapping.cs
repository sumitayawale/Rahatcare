using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;

namespace ElderCare.Api.Services;

public static class Mapping
{
    public static UserDto ToDto(this User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role.ToString(), u.Address,
        u.EmergencyContact, u.SkillList.Select(s => s.ToString()).ToList(), u.Bio, u.IsVerified);

    public static ServiceDto ToDto(this ServiceOffering s) =>
        new(s.Id, s.Category.ToString(), s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive);

    /// <summary>
    /// CR-002: viewer-aware booking mapping.
    /// - Admin, and the elder who owns the booking: full details.
    /// - Caregiver assigned to the booking while Accepted/InProgress: full elder contact details (phone, address, notes).
    /// - Caregiver on a Completed booking: elder name, service and rating only (no phone, address or notes).
    /// - Anyone else (e.g. a caregiver no longer/never assigned, unknown role): no elder contact details.
    /// </summary>
    public static BookingDto ToDto(this Booking b, int viewerId, UserRole viewerRole)
    {
        var showContact = CanSeeElderContact(b, viewerId, viewerRole);
        return new(b.Id, b.Service!.ToDto(), b.Status.ToString(), b.ScheduledAt,
            showContact ? b.Address : "", showContact ? b.Notes : "", b.ElderId, b.Elder?.FullName ?? "",
            showContact ? b.Elder?.Phone ?? "" : "", b.CaregiverId,
            b.Caregiver?.FullName, b.Caregiver?.Phone, b.Rating, b.Review, b.CreatedAt, b.CompletedAt);
    }

    public static bool CanSeeElderContact(Booking b, int viewerId, UserRole viewerRole) => viewerRole switch
    {
        UserRole.Admin => true,
        UserRole.Elder => b.ElderId == viewerId,
        UserRole.Caregiver => b.CaregiverId == viewerId && b.Status is BookingStatus.Accepted or BookingStatus.InProgress,
        _ => false,
    };

    /// <summary>CR-002: reduced open-job view for caregivers browsing requests they have not accepted.</summary>
    public static OpenJobDto ToOpenJobDto(this Booking b) => new(b.Id, b.Service!.ToDto(), b.Status.ToString(),
        b.ScheduledAt, AreaOf(b.Address));

    /// <summary>
    /// Coarse locality: the last comma-separated part of the address (e.g. "12 MG Road, Pune" -> "Pune").
    /// An address without a comma gives no area, so a single-line street address is never exposed.
    /// </summary>
    public static string AreaOf(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "";
        var parts = address.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length >= 2 ? parts[^1] : "";
    }

    public static SosDto ToDto(this SosAlert a) => new(a.Id, a.ElderId, a.Elder?.FullName ?? "", a.Elder?.Phone ?? "",
        a.Elder?.Address ?? "", a.Elder?.EmergencyContact ?? "", a.Message, a.Resolved, a.CreatedAt);
}
