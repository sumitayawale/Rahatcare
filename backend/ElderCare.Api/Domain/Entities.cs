namespace ElderCare.Api.Domain;

/// <summary>CR-019: Family = relative who arranges care for managed elders (e.g. a child in the UAE for a parent in India).</summary>
public enum UserRole { Elder, Caregiver, Admin, Family }

public enum ServiceCategory { Bathing, Nursing, HelpingHand, Physiotherapy } // CR-033: + Physiotherapy (its own skill)

/// <summary>CR-032: a caregiver's gender, asked at sign-up; used only to match "women caregivers only" visits.</summary>
public enum CaregiverGender { PreferNotToSay, Female, Male }

/// <summary>CR-038: who the emergency contact is to the elder. Family = the managing family member (filled in for them).</summary>
public enum EmergencyRelation { Son, Daughter, Spouse, Sibling, Friend, Neighbour, Other, Family }

/// <summary>CR-018: launch markets.</summary>
public enum Country { India, UAE }

public enum BookingStatus { Requested, Accepted, InProgress, Completed, Cancelled }

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public Country Country { get; set; } = Country.India; // CR-018
    // CR-013: structured address. AddressLine is private; Locality + City form the coarse "area".
    public string AddressLine { get; set; } = "";
    public string Locality { get; set; } = "";
    public string City { get; set; } = "";
    public string Pincode { get; set; } = "";
    /// <summary>Legacy free text (before CR-038). Kept; the API shows it only when no structured contact exists.</summary>
    public string EmergencyContact { get; set; } = "";
    // CR-038: structured emergency contact (elders), with the contact's consent to be messaged about the elder's care.
    public string EmergencyContactName { get; set; } = "";
    public EmergencyRelation? EmergencyContactRelation { get; set; }
    /// <summary>E.164, e.g. "+919000000099" (see PhoneRules).</summary>
    public string EmergencyContactPhone { get; set; } = "";
    /// <summary>When the consent box was ticked for exactly this contact (cleared when the contact changes).</summary>
    public DateTime? EmergencyContactConsentAt { get; set; }
    /// <summary>Who ticked it: the elder themselves, or the managing family member.</summary>
    public int? EmergencyContactConsentByUserId { get; set; }
    /// <summary>Which consent sentence was shown (e.g. "v1-2026-12"), so a reviewed v2 can be rolled out later.</summary>
    public string? EmergencyContactConsentVersion { get; set; }
    /// <summary>CR-038: the account holder's own agreement to receive messages about care (family sign-up).</summary>
    public DateTime? MessagesConsentAt { get; set; }
    public string? MessagesConsentVersion { get; set; }
    // Caregiver-only fields
    public string Skills { get; set; } = "";          // comma separated ServiceCategory names
    public string Bio { get; set; } = "";
    public bool IsVerified { get; set; }
    /// <summary>CR-032: personal data — shown to the caregiver themselves and admins, used for matching; never listed to elders.</summary>
    public CaregiverGender Gender { get; set; } = CaregiverGender.PreferNotToSay;
    /// <summary>CR-032 (elders): pre-ticks "Women caregivers only" on new bookings.</summary>
    public bool PrefersWomenCaregivers { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// CR-011: copied into every access token; changing it makes all of the user's existing access tokens invalid
    /// at their next request (checked in JwtBearer OnTokenValidated). Changed when an admin revokes a caregiver.
    /// </summary>
    public string SecurityStamp { get; set; } = NewSecurityStamp();
    public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");

    // CR-019: an elder managed by a Family user. Managed elders have no email/password and cannot log in.
    public int? ManagedByUserId { get; set; }
    public User? ManagedBy { get; set; }
    /// <summary>CR-019: health/mobility notes for a managed elder (sensitive; family, admin and assigned caregiver only).</summary>
    public string CareNotes { get; set; } = "";

    // CR-027: daily "I'm OK" check-in (elders only). Deadline in the elder's local time, minutes after midnight.
    public bool CheckInEnabled { get; set; }
    public int CheckInDeadlineMinutes { get; set; } = 11 * 60;
    /// <summary>When check-in was last switched on: days before this are never counted as missed.</summary>
    public DateTime? CheckInEnabledAt { get; set; }

    public IEnumerable<ServiceCategory> SkillList =>
        Skills.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
              .Select(s => Enum.TryParse<ServiceCategory>(s, out var c) ? (ServiceCategory?)c : null)
              .Where(c => c.HasValue).Select(c => c!.Value);
}

public class ServiceOffering
{
    public int Id { get; set; }
    public ServiceCategory Category { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int DurationMinutes { get; set; }
    // CR-018: one price per launch market (two columns; see hand-off for why not a price table yet).
    public decimal PriceInr { get; set; }
    public decimal PriceAed { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Booking
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    public int ServiceOfferingId { get; set; }
    public ServiceOffering? Service { get; set; }
    public int? CaregiverId { get; set; }
    public User? Caregiver { get; set; }
    /// <summary>
    /// CR-016: name of the caregiver who was assigned when the booking was cancelled. Cancelling still clears CaregiverId
    /// (CR-002: the caregiver loses access); this snapshot only lets the elder, family and admin see who it was.
    /// </summary>
    public string CancelledCaregiverName { get; set; } = "";
    public DateTime ScheduledAt { get; set; }
    // CR-018: country of the visit (from the elder) and the price/currency agreed at booking time.
    public Country Country { get; set; } = Country.India;
    public decimal Price { get; set; }
    public string Currency { get; set; } = "INR";
    // CR-013: structured address of the visit (defaults to the elder's profile address).
    public string AddressLine { get; set; } = "";
    public string Locality { get; set; } = "";
    public string City { get; set; } = "";
    public string Pincode { get; set; } = "";
    public string Notes { get; set; } = "";
    public BookingStatus Status { get; set; } = BookingStatus.Requested;
    public int? Rating { get; set; }
    public string Review { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    // CR-019: booked by a family member on behalf of a managed elder; covered by the elder's care plan.
    public int? BookedByUserId { get; set; }
    public bool CoveredByPlan { get; set; }
    public int? PlanSubscriptionId { get; set; }

    // CR-032: only caregivers who chose Female may see / accept a women-only visit. A preferred caregiver (one who
    // visited this elder before) has the job to themselves until PreferredHoldUntil; then it opens to all eligible caregivers.
    public bool WomenOnly { get; set; }
    public int? PreferredCaregiverId { get; set; }
    public User? PreferredCaregiver { get; set; }
    public DateTime? PreferredHoldUntil { get; set; }

    // CR-031: "I've arrived" by the assigned caregiver. The selfie is stored in ArrivalPhotos (never on this row);
    // the location is optional (browser geolocation) and admin-only. Photo and location are deleted after 30 days.
    public DateTime? ArrivedAt { get; set; }
    public bool HasArrivalPhoto { get; set; }
    public double? ArrivalLatitude { get; set; }
    public double? ArrivalLongitude { get; set; }
    public double? ArrivalAccuracyMeters { get; set; }
}

/// <summary>
/// CR-009: rotating refresh token. Only the SHA-256 hash of the random value is stored.
/// A revoked token that is presented again signals theft: the whole family for that user is revoked.
/// </summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    /// <summary>CR-015: set (with RevokedAt) only when the token was rotated by a refresh — not on logout or revoke.</summary>
    public DateTime? RotatedAt { get; set; }
    public int? ReplacedById { get; set; }
    /// <summary>
    /// CR-011 review: the user's security stamp when this token was issued. A refresh is refused unless it still matches
    /// (null = issued before stamps existed = refused), so no session survives a revoke, even one racing with a refresh.
    /// </summary>
    public string? SecurityStamp { get; set; }
}

public class SosAlert
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    /// <summary>CR-019: set when a family member raised the alert for a managed elder.</summary>
    public int? RaisedByUserId { get; set; }
    public User? RaisedBy { get; set; }
    public string Message { get; set; } = "";
    public bool Resolved { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}

/// <summary>CR-019: a monthly care plan, e.g. "Parents in India — Care Plan" (AED 499 / month).</summary>
public class CarePlan
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Country where the elder lives (the plan is sold for elders in this country).</summary>
    public Country ElderCountry { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "AED";
    public bool IsActive { get; set; } = true;
    public List<CarePlanItem> Items { get; set; } = [];
}

/// <summary>CR-019: visits of one service included per calendar month.</summary>
public class CarePlanItem
{
    public int Id { get; set; }
    public int CarePlanId { get; set; }
    public int ServiceOfferingId { get; set; }
    public ServiceOffering? Service { get; set; }
    public int VisitsPerMonth { get; set; }
}

public enum SubscriptionStatus { Pending, Active, Cancelled }

/// <summary>
/// CR-019: a family member's plan for one managed elder. Pending until an admin activates it after payment is
/// received offline. Price and currency are snapshots of the plan price at request time.
/// </summary>
public class PlanSubscription
{
    public int Id { get; set; }
    public int FamilyUserId { get; set; }
    public User? FamilyUser { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    public int CarePlanId { get; set; }
    public CarePlan? CarePlan { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Pending;
    public decimal Price { get; set; }
    public string Currency { get; set; } = "AED";
    /// <summary>
    /// The paid period [start, end) as UTC instants, in whole calendar months of the elder's local time.
    /// Activation pays the current month; each "Record next month's payment" moves the end one month on.
    /// Visits are covered only when scheduled inside this period.
    /// </summary>
    public DateTime? CurrentPeriodStart { get; set; }
    public DateTime? CurrentPeriodEnd { get; set; }
    /// <summary>Months paid so far (activation = 1, +1 per recorded payment).</summary>
    public int PaidMonths { get; set; }
    public DateTime? LastPaymentAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}
