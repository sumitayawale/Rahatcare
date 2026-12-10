namespace ElderCare.Api.Domain;

public enum UserRole { Elder, Caregiver, Admin }

public enum ServiceCategory { Bathing, Nursing, HelpingHand }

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
    public string EmergencyContact { get; set; } = "";
    // Caregiver-only fields
    public string Skills { get; set; } = "";          // comma separated ServiceCategory names
    public string Bio { get; set; } = "";
    public bool IsVerified { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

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
    public int? ReplacedById { get; set; }
}

public class SosAlert
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    public string Message { get; set; } = "";
    public bool Resolved { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}
