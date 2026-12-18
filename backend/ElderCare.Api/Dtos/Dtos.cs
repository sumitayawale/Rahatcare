using System.ComponentModel.DataAnnotations;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;

namespace ElderCare.Api.Dtos;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    // CR-038: checked and stored in international form by PhoneRules (by the account's country).
    [Required, StringLength(PhoneRules.MaxInputLength)] string Phone,
    // CR-007: at least 8 characters with at least one letter and one digit.
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters"),
     RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must include at least one letter and one number")]
    string Password,
    [Required] UserRole Role,
    [Required] Country? Country,
    // CR-013: structured address, required for elders (checked in AddressRules).
    [StringLength(AddressRules.LineMax)] string? AddressLine,
    [StringLength(AddressRules.PartMax)] string? Locality,
    [StringLength(AddressRules.PartMax)] string? City,
    [RegularExpression(AddressRules.PincodePattern, ErrorMessage = AddressRules.PincodeMessage)] string? Pincode,
    [StringLength(200)] string? EmergencyContact, // legacy free text — no longer used (CR-038: EmergencyContactDetails)
    List<ServiceCategory>? Skills,
    string? Bio,
    CaregiverGender? Gender = null, // CR-032: required for caregivers
    EmergencyContactRequest? EmergencyContactDetails = null, // CR-038: required for elders, with the consent tick
    bool MessagesConsent = false); // CR-038: family sign-up — "I agree to receive messages about my parent's care"

/// <summary>CR-038: a structured emergency contact. Phone in any accepted format; stored as E.164.</summary>
public record EmergencyContactRequest(
    [StringLength(100)] string? Name,
    EmergencyRelation? Relation,
    [StringLength(PhoneRules.MaxInputLength)] string? Phone,
    bool Consent = false,
    bool UseFamilyAsContact = false); // CR-038 review: family only — "make me (the family member) the contact"

/// <summary>CR-038: the stored contact. ConsentBy = "Elder" or "Family"; null ConsentAt = "not confirmed yet".</summary>
public record EmergencyContactDto(string Name, string? Relation, string Phone, DateTime? ConsentAt, string? ConsentBy, string? ConsentVersion);

/// <summary>CR-038: one stored number that is not in international form (admin list).</summary>
public record PhoneToFixDto(int UserId, string Name, string Role, string Field, string Value);

/// <summary>CR-038: GET/PUT emergency contact. Display = what other screens show (the old free text if nothing structured yet).</summary>
public record EmergencyContactResponse(EmergencyContactDto? Details, string Display);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record UserDto(int Id, string FullName, string Email, string Phone, string Role, string Country, string Currency,
    string AddressLine, string Locality, string City, string Pincode, string Address,
    string EmergencyContact, List<string> Skills, string Bio, bool IsVerified,
    string? Gender = null, // CR-032: caregivers only (their own profile, and admins)
    bool PrefersWomenCaregivers = false, // CR-032: elders
    EmergencyContactDto? EmergencyContactDetails = null, // CR-038: elders (EmergencyContact stays as a display string)
    bool PhoneNeedsFixing = false); // CR-038: the stored phone is not in international form (old data)

/// <summary>CR-018: every amount carries its currency.</summary>
public record MoneyDto(decimal Amount, string Currency);

/// <summary>CR-018: Prices has one entry per market (INR for India, AED for UAE).</summary>
public record ServiceDto(int Id, string Category, string Name, string Description, int DurationMinutes, List<MoneyDto> Prices, bool IsActive);

public record UpsertServiceRequest(
    [Required] ServiceCategory Category,
    [Required, StringLength(100)] string Name,
    [Required, StringLength(500)] string Description,
    [Range(15, 1440)] int DurationMinutes,
    [Range(0, 100000)] decimal PriceInr,
    [Range(0, 100000)] decimal PriceAed,
    bool IsActive = true);

public record CreateBookingRequest(
    [Required] int ServiceId,
    [Required] DateTime ScheduledAt,
    // CR-013: all four parts, or none to use the elder's profile address.
    [StringLength(AddressRules.LineMax)] string? AddressLine,
    [StringLength(AddressRules.PartMax)] string? Locality,
    [StringLength(AddressRules.PartMax)] string? City,
    [RegularExpression(AddressRules.PincodePattern, ErrorMessage = AddressRules.PincodeMessage)] string? Pincode,
    [StringLength(500)] string? Notes,
    bool? WomenOnly = null,            // CR-032: null = the elder's saved preference
    int? PreferredCaregiverId = null); // CR-032: "Ask <name> first" (a caregiver who visited this elder before)

public record RateBookingRequest([Range(1, 5)] int Rating, [StringLength(500)] string? Review);

/// <remarks>Address fields (and Notes, ElderPhone) are empty unless the viewer may see the elder's contact details (CR-002).</remarks>
/// <remarks>CR-018: Price is the amount agreed when the booking was made (later price changes don't alter it).</remarks>
public record BookingDto(int Id, ServiceDto Service, string Status, DateTime ScheduledAt, string Country, MoneyDto Price,
    string AddressLine, string Locality, string City, string Pincode, string Address, string Notes,
    int ElderId, string ElderName, string ElderPhone, int? CaregiverId, string? CaregiverName, string? CaregiverPhone,
    int? Rating, string Review, DateTime CreatedAt, DateTime? CompletedAt,
    bool CoveredByPlan, // CR-019: true = "Included in plan" — no charge to the family; Price stays the visit's normal value
    string? CancelledCaregiverName, // CR-016: who was assigned when it was cancelled (elder, family and admin only; no phone)
    DateTime? ArrivedAt = null, bool HasArrivalPhoto = false, // CR-031
    ArrivalLocationDto? ArrivalLocation = null, // CR-031: admin only
    bool WomenOnly = false, string? PreferredCaregiverName = null); // CR-032

/// <summary>CR-031: where the caregiver's browser said they were when they pressed "I've arrived" (admin only).</summary>
public record ArrivalLocationDto(double Latitude, double Longitude, double? AccuracyMeters);

/// <summary>
/// CR-002: reduced view of an open request for caregivers who have not accepted it yet.
/// Only service, status, time and a coarse area; never the elder's name, phone, full address or notes.
/// </summary>
public record OpenJobDto(int Id, ServiceDto Service, string Status, DateTime ScheduledAt, string Area, MoneyDto Price,
    string? AskedForYouBy = null); // CR-032: the elder's first name, only for the caregiver they asked for

public record SosRequest([StringLength(300)] string? Message);

/// <remarks>CR-019: RaisedBy* are set when a family member raised the alert for a managed elder.</remarks>
public record SosDto(int Id, int ElderId, string ElderName, string ElderPhone, string Address, string EmergencyContact,
    string Message, bool Resolved, DateTime CreatedAt, string? RaisedByName, string? RaisedByPhone,
    string ElderCountry, // CR-024: the elder's country, for showing the time in their zone
    MedicalIdDto? MedicalId = null, // CR-029: admin SOS list only
    EmergencyContactDto? EmergencyContactDetails = null); // CR-038: for the admin's "Call emergency contact" button

/// <summary>CR-004: verify/revoke result. InProgressBookings need manual follow-up by operations.</summary>
public record CaregiverVerificationDto(UserDto User, int ReturnedToOpenBookings, int InProgressBookings);

public record AdminStatsDto(int Elders, int Caregivers, int PendingVerifications, int OpenBookings,
    int CompletedBookings, int ActiveSos, List<MoneyDto> Revenue, // CR-018: booking revenue (GMV) per currency, excl. plan visits
    int ActivePlans, int PendingPlans, MoneyDto PlanRevenuePerMonth, // CR-019: plan revenue kept separate from GMV
    List<MoneyDto> PlanVisitsValue, // CR-019 review: normal value of completed plan visits, per currency (not revenue)
    int PaymentDuePlans); // CR-022: Active plans whose paid period has ended (not counted in ActivePlans / plan revenue)

/// <summary>CR-019 review: a caregiver's share of completed visits (plan visits included), per currency.</summary>
public record CaregiverEarningsDto(int SharePercent, List<MoneyDto> Earned);

/// <summary>CR-020: public, non-sensitive settings the frontend needs.</summary>
/// <summary>CR-020 demo flag; CR-028 support contact settings (WhatsApp numbers per country, E.164 digits).</summary>
public record AppConfigDto(bool DemoMode, string CallbackPromise, Dictionary<string, string> WhatsApp, ConsentTextsDto? Consent = null);

/// <summary>CR-038: the consent sentences the forms show, with their version id.</summary>
public record ConsentTextsDto(string Version, string EmergencyContact, string FamilyMessages);

// ---------- CR-019: family accounts, managed elders, care plans ----------

/// <summary>An elder managed by a family member (no login). CareNotes are sensitive: family and admin only.</summary>
public record ManagedElderDto(int Id, string FullName, string Phone, string Country, string Currency,
    string AddressLine, string Locality, string City, string Pincode, string Address, string EmergencyContact, string CareNotes,
    EmergencyContactDto? EmergencyContactDetails = null); // CR-038

public record UpsertManagedElderRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, StringLength(PhoneRules.MaxInputLength)] string Phone, // CR-038: by the parent's country
    [Required] Country? Country,
    [Required, StringLength(AddressRules.LineMax)] string AddressLine,
    [Required, StringLength(AddressRules.PartMax)] string Locality,
    [Required, StringLength(AddressRules.PartMax)] string City,
    [RegularExpression(AddressRules.PincodePattern, ErrorMessage = AddressRules.PincodeMessage)] string? Pincode,
    [StringLength(200)] string? EmergencyContact, // legacy free text — no longer used (CR-038)
    [StringLength(500)] string? CareNotes,
    EmergencyContactRequest? EmergencyContactDetails = null, // CR-038: optional; on edit, missing = leave unchanged
    bool UseFamilyAsContact = false); // CR-038 review: explicit "the family member is the contact"

public record CarePlanItemDto(int ServiceId, string ServiceName, int VisitsPerMonth);

public record CarePlanDto(int Id, string Name, string Description, string ElderCountry, MoneyDto Price, List<CarePlanItemDto> Items);

public record RequestPlanRequest([Required] int CarePlanId);

/// <summary>Admins see the family member's contact details to arrange payment; family members see their own.</summary>
public record PlanSubscriptionDto(int Id, int CarePlanId, string PlanName, string Status, MoneyDto Price,
    int ElderId, string ElderName, string ElderCity, int FamilyUserId, string FamilyName, string FamilyPhone, string FamilyEmail,
    DateTime? CurrentPeriodStart, DateTime? CurrentPeriodEnd, DateTime CreatedAt, DateTime? ActivatedAt, DateTime? CancelledAt,
    int PaidMonths, DateTime? LastPaymentAt, // CR-019 review: CurrentPeriodEnd = paid until (exclusive)
    string ElderCountry); // CR-024: the parent's country, so plan dates are shown in their zone

public record AllowanceDto(int ServiceId, string ServiceName, int Used, int Included);

/// <summary>Monthly summary for one managed elder: plan, allowance used this month and this month's visits.</summary>
public record ElderSummaryDto(ManagedElderDto Elder, PlanSubscriptionDto? Plan, List<AllowanceDto> Allowance,
    DateTime MonthStart, DateTime MonthEnd, List<BookingDto> Visits);

public record FamilySosRequest([StringLength(300)] string? Message);

// ---------- CR-027: daily "I'm OK" check-in ----------

/// <param name="Deadline">Local time "HH:mm" in the elder's zone (<paramref name="Zone"/>).</param>
/// <param name="Missed">Enabled, the deadline has passed today and nobody has confirmed (and the team hasn't closed it).</param>
public record CheckInStatusDto(int ElderId, string ElderName, string Country, bool Enabled, string Deadline, string Zone,
    string LocalDate, bool DoneToday, string? ConfirmedByName, string? ConfirmedByRole, DateTime? ConfirmedAt, bool Missed,
    List<string> OpenMissedDays,  // batch A review: local dates of misses the team hasn't handled yet (newest first)
    string? TeamActionToday);     // "CalledAllFine" / "EscalatedToSos" when the team handled today's miss

public record CheckInSettingsRequest(
    [Required] bool? Enabled,
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Please give the time as HH:mm, e.g. 11:00")] string? Deadline);

/// <summary>Admin list: an elder who missed today's check-in (contact details to phone them).</summary>
public record MissedCheckInDto(int ElderId, string ElderName, string ElderPhone, string Address, string EmergencyContact,
    string Country, string LocalDate, string Deadline, DateTime DeadlineUtc, string? FamilyName, string? FamilyPhone,
    EmergencyContactDto? EmergencyContactDetails = null); // CR-038

// ---------- CR-028: "Please call me" ----------

public record CreateCallbackRequest(CallbackReason? Reason, int? ElderId);

/// <param name="AlreadyOpen">True when the requester already had an open request (no duplicate was created).</param>
public record CallbackDto(int Id, string Reason, DateTime CreatedAt, DateTime? DoneAt,
    int RequestedByUserId, string RequestedByName, string RequestedByPhone, string RequestedByRole, string Country,
    int? ElderId, string? ElderName, bool AlreadyOpen);

// ---------- CR-029: Medical ID (sensitive health data) ----------

/// <param name="UpdatedAt">Null when nothing has been filled in yet.</param>
public record MedicalIdDto(string BloodGroup, string Allergies, string Conditions, string Medicines, string DoctorName,
    string DoctorPhone, string InsuranceProvider, string InsurancePolicyNumber, string Notes, DateTime? UpdatedAt,
    List<MedicineDto>? Schedule = null); // CR-030: the structured, active medicines (shown next to the free text)

/// <summary>
/// CR-050: what a visiting caregiver sees of the Medical ID. The doctor's phone and the insurance provider / policy number
/// are not part of this type at all, so they can never be sent to a caregiver.
/// </summary>
public record CaregiverMedicalIdDto(string BloodGroup, string Allergies, string Conditions, string Medicines, string DoctorName,
    string Notes, DateTime? UpdatedAt, List<MedicineDto>? Schedule = null);

public record UpsertMedicalIdRequest(
    BloodGroup? BloodGroup,
    [StringLength(MedicalLimits.Text)] string? Allergies,
    [StringLength(MedicalLimits.Text)] string? Conditions,
    [StringLength(MedicalLimits.Medicines)] string? Medicines,
    [StringLength(MedicalLimits.Name)] string? DoctorName,
    [StringLength(PhoneRules.MaxInputLength)] string? DoctorPhone, // CR-038: stored in international form (landlines allowed)
    [StringLength(MedicalLimits.Name)] string? InsuranceProvider,
    [StringLength(MedicalLimits.Policy)] string? InsurancePolicyNumber,
    [StringLength(MedicalLimits.Text)] string? Notes);

// ---------- CR-030: medicine reminders ----------

public record MedicineDto(int Id, string Name, string Dose, List<string> Times, string WithFood, string StartDate, string? EndDate,
    string Notes, bool Active);

public record UpsertMedicineRequest(
    [Required, StringLength(MedicineLimits.Name, MinimumLength = 1)] string Name,
    [StringLength(MedicineLimits.Dose)] string? Dose,
    [Required, MinLength(1, ErrorMessage = "Please add at least one time of day"),
     MaxLength(MedicineLimits.MaxTimesPerDay, ErrorMessage = "At most 6 times a day")] List<string> Times,
    WithFood? WithFood,
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "Please give the date as yyyy-mm-dd")] string? StartDate,
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "Please give the date as yyyy-mm-dd")] string? EndDate,
    [StringLength(MedicineLimits.Notes)] string? Notes,
    bool? Active);

/// <param name="Status">Upcoming (before its time), Due (up to the missed limit after it), Taken, or Missed.</param>
public record DoseDto(int MedicineId, string Name, string Dose, string WithFood, string Time, DateTime DueAt, string Status,
    DateTime? TakenAt, string? MarkedByName, string? MarkedByRole, string LocalDate = "");

public record TodayDosesDto(int ElderId, string ElderName, string Country, string Zone, string LocalDate, List<DoseDto> Doses, DoseDto? Next,
    List<DoseDto>? MissedYesterday = null); // batch B review: yesterday's misses (e.g. a 23:00 dose) stay visible

public record MarkDoseRequest(
    [Required, RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Please give the time as HH:mm")] string Time,
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "Please give the date as yyyy-mm-dd")] string? Date = null); // null = today

public record DayAdherenceDto(string LocalDate, int Taken, int Due);

/// <summary>Taken out of due (Taken + Missed) doses: today so far, and the last 7 days including today.</summary>
public record AdherenceDto(int TodayTaken, int TodayDue, int WeekTaken, int WeekDue, List<DayAdherenceDto> Days);

public record MissedDosesDto(int ElderId, string ElderName, string ElderPhone, string Country, string? FamilyName, string? FamilyPhone,
    List<DoseDto> Missed);

// ---------- CR-032: same caregiver again, women-only ----------

/// <summary>A caregiver who completed a visit for this elder (names only — no gender, no contact details).</summary>
public record PastCaregiverDto(int CaregiverId, string Name, bool Favourite, DateTime LastVisit);

public record VisitPreferencesDto(bool WomenCaregiversOnly);

public record VisitPreferencesRequest([Required] bool? WomenCaregiversOnly);

public record SetGenderRequest([Required] CaregiverGender? Gender);

public record FavouriteRequest([Required] bool? Favourite);
