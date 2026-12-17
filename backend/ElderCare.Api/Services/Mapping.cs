using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;

namespace ElderCare.Api.Services;

public static class Mapping
{
    public static UserDto ToDto(this User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role.ToString(),
        u.Country.ToString(), Money.CurrencyFor(u.Country),
        u.AddressLine, u.Locality, u.City, u.Pincode, AddressRules.Format(u.AddressLine, u.Locality, u.City, u.Pincode),
        EmergencyContactRules.Display(u), u.SkillList.Select(s => s.ToString()).ToList(), u.Bio, u.IsVerified,
        u.Role == UserRole.Caregiver ? u.Gender.ToString() : null, u.PrefersWomenCaregivers,
        u.Role == UserRole.Elder ? EmergencyContactRules.ToDto(u) : null, !PhoneRules.IsE164(u.Phone));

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
            b.Caregiver?.FullName, b.Caregiver?.Phone, b.Rating, b.Review, b.CreatedAt, b.CompletedAt, b.CoveredByPlan,
            // CR-016: never shown to caregivers; empty when no caregiver was assigned.
            showContact && viewerRole != UserRole.Caregiver && b.CancelledCaregiverName != "" ? b.CancelledCaregiverName : null,
            // CR-031: arrival time for everyone who sees the booking; the location for admins only.
            b.ArrivedAt, b.HasArrivalPhoto,
            viewerRole == UserRole.Admin && b.ArrivalLatitude is { } lat && b.ArrivalLongitude is { } lng
                ? new ArrivalLocationDto(lat, lng, b.ArrivalAccuracyMeters) : null,
            // CR-032: the elder / family / admin see whom they asked for; caregivers see the women-only flag only.
            b.WomenOnly, viewerRole is UserRole.Caregiver ? null : b.PreferredCaregiver?.FullName);
    }

    public static bool CanSeeElderContact(Booking b, int viewerId, UserRole viewerRole) => viewerRole switch
    {
        UserRole.Admin => true,
        UserRole.Elder => b.ElderId == viewerId,
        UserRole.Family => b.Elder?.ManagedByUserId == viewerId, // CR-019: same view as the elder
        UserRole.Caregiver => b.CaregiverId == viewerId && b.Status is BookingStatus.Accepted or BookingStatus.InProgress,
        _ => false,
    };

    /// <summary>
    /// CR-002/CR-013: reduced open-job view for caregivers browsing requests they have not accepted.
    /// Area is "Locality, City" from the structured fields only; never the address line or PIN code.
    /// </summary>
    /// <param name="viewerId">CR-032: the caregiver looking; only the one the elder asked for sees the elder's first name.</param>
    public static OpenJobDto ToOpenJobDto(this Booking b, int? viewerId = null) => new(b.Id, b.Service!.ToDto(), b.Status.ToString(),
        b.ScheduledAt, AddressRules.Area(b.Locality, b.City), new MoneyDto(b.Price, b.Currency),
        viewerId is not null && b.PreferredCaregiverId == viewerId ? (b.Elder?.FullName ?? "").Split(' ')[0] : null);

    public static SosDto ToDto(this SosAlert a) => new(a.Id, a.ElderId, a.Elder?.FullName ?? "", a.Elder?.Phone ?? "",
        a.Elder is null ? "" : AddressRules.Format(a.Elder.AddressLine, a.Elder.Locality, a.Elder.City, a.Elder.Pincode),
        a.Elder is null ? "" : EmergencyContactRules.Display(a.Elder), a.Message, a.Resolved, a.CreatedAt, a.RaisedBy?.FullName, a.RaisedBy?.Phone,
        a.Elder?.Country.ToString() ?? "", // CR-024: so the admin sees the alert time in the elder's zone
        EmergencyContactDetails: a.Elder is null ? null : EmergencyContactRules.ToDto(a.Elder)); // CR-038

    // ---------- CR-019 ----------

    public static ManagedElderDto ToManagedDto(this User u) => new(u.Id, u.FullName, u.Phone, u.Country.ToString(),
        Money.CurrencyFor(u.Country), u.AddressLine, u.Locality, u.City, u.Pincode,
        AddressRules.Format(u.AddressLine, u.Locality, u.City, u.Pincode), EmergencyContactRules.Display(u), u.CareNotes,
        EmergencyContactRules.ToDto(u));

    public static CarePlanDto ToDto(this CarePlan p) => new(p.Id, p.Name, p.Description, p.ElderCountry.ToString(),
        new MoneyDto(p.Price, p.Currency),
        p.Items.OrderBy(i => i.Id).Select(i => new CarePlanItemDto(i.ServiceOfferingId, i.Service?.Name ?? "", i.VisitsPerMonth)).ToList());

    public static PlanSubscriptionDto ToDto(this PlanSubscription s) => new(s.Id, s.CarePlanId, s.CarePlan?.Name ?? "",
        s.Status.ToString(), new MoneyDto(s.Price, s.Currency), s.ElderId, s.Elder?.FullName ?? "", s.Elder?.City ?? "",
        s.FamilyUserId, s.FamilyUser?.FullName ?? "", s.FamilyUser?.Phone ?? "", s.FamilyUser?.Email ?? "",
        s.CurrentPeriodStart, s.CurrentPeriodEnd, s.CreatedAt, s.ActivatedAt, s.CancelledAt, s.PaidMonths, s.LastPaymentAt,
        s.Elder?.Country.ToString() ?? ""); // CR-024

    // ---------- CR-029 ----------

    public static MedicalIdDto ToDto(this MedicalInfo m) => new(m.BloodGroup.ToString(), m.Allergies, m.Conditions, m.Medicines,
        m.DoctorName, m.DoctorPhone, m.InsuranceProvider, m.InsurancePolicyNumber, m.Notes, m.UpdatedAt);
}
