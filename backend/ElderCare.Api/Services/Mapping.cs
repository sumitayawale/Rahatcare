using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;

namespace ElderCare.Api.Services;

public static class Mapping
{
    public static UserDto ToDto(this User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role.ToString(),
        u.Country.ToString(), Money.CurrencyFor(u.Country),
        u.AddressLine, u.Locality, u.City, u.Pincode, AddressRules.Format(u.AddressLine, u.Locality, u.City, u.Pincode),
        u.EmergencyContact, u.SkillList.Select(s => s.ToString()).ToList(), u.Bio, u.IsVerified);

    public static ServiceDto ToDto(this ServiceOffering s) =>
        new(s.Id, s.Category.ToString(), s.Name, s.Description, s.DurationMinutes,
            [new MoneyDto(s.PriceInr, Money.Inr), new MoneyDto(s.PriceAed, Money.Aed)], s.IsActive);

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
        return new(b.Id, b.Service!.ToDto(), b.Status.ToString(), b.ScheduledAt, b.Country.ToString(), new MoneyDto(b.Price, b.Currency),
            showContact ? b.AddressLine : "", showContact ? b.Locality : "", showContact ? b.City : "",
            showContact ? b.Pincode : "", showContact ? AddressRules.Format(b.AddressLine, b.Locality, b.City, b.Pincode) : "",
            showContact ? b.Notes : "", b.ElderId, b.Elder?.FullName ?? "",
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

    /// <summary>
    /// CR-002/CR-013: reduced open-job view for caregivers browsing requests they have not accepted.
    /// Area is "Locality, City" from the structured fields only; never the address line or PIN code.
    /// </summary>
    public static OpenJobDto ToOpenJobDto(this Booking b) => new(b.Id, b.Service!.ToDto(), b.Status.ToString(),
        b.ScheduledAt, AddressRules.Area(b.Locality, b.City), new MoneyDto(b.Price, b.Currency));

    public static SosDto ToDto(this SosAlert a) => new(a.Id, a.ElderId, a.Elder?.FullName ?? "", a.Elder?.Phone ?? "",
        a.Elder is null ? "" : AddressRules.Format(a.Elder.AddressLine, a.Elder.Locality, a.Elder.City, a.Elder.Pincode),
        a.Elder?.EmergencyContact ?? "", a.Message, a.Resolved, a.CreatedAt);
}
