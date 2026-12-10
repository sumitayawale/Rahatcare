namespace ElderCare.Api.Domain;

public enum UserRole { Elder, Caregiver, Admin }

public enum ServiceCategory { Bathing, Nursing, HelpingHand }

public enum BookingStatus { Requested, Accepted, InProgress, Completed, Cancelled }

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public string Address { get; set; } = "";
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
    public decimal Price { get; set; }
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
    public string Address { get; set; } = "";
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
