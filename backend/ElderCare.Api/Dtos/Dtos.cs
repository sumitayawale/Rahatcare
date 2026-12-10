using System.ComponentModel.DataAnnotations;
using ElderCare.Api.Domain;

namespace ElderCare.Api.Dtos;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, Phone] string Phone,
    // CR-007: at least 8 characters with at least one letter and one digit.
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters"),
     RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "Password must include at least one letter and one number")]
    string Password,
    [Required] UserRole Role,
    string? Address,
    string? EmergencyContact,
    List<ServiceCategory>? Skills,
    string? Bio);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record UserDto(int Id, string FullName, string Email, string Phone, string Role, string Address,
    string EmergencyContact, List<string> Skills, string Bio, bool IsVerified);

public record ServiceDto(int Id, string Category, string Name, string Description, int DurationMinutes, decimal Price, bool IsActive);

public record UpsertServiceRequest(
    [Required] ServiceCategory Category,
    [Required, StringLength(100)] string Name,
    [Required, StringLength(500)] string Description,
    [Range(15, 1440)] int DurationMinutes,
    [Range(0, 100000)] decimal Price,
    bool IsActive = true);

public record CreateBookingRequest(
    [Required] int ServiceId,
    [Required] DateTime ScheduledAt,
    [StringLength(300)] string? Address,
    [StringLength(500)] string? Notes);

public record RateBookingRequest([Range(1, 5)] int Rating, [StringLength(500)] string? Review);

public record BookingDto(int Id, ServiceDto Service, string Status, DateTime ScheduledAt, string Address, string Notes,
    int ElderId, string ElderName, string ElderPhone, int? CaregiverId, string? CaregiverName, string? CaregiverPhone,
    int? Rating, string Review, DateTime CreatedAt, DateTime? CompletedAt);

/// <summary>
/// CR-002: reduced view of an open request for caregivers who have not accepted it yet.
/// Only service, status, time and a coarse area; never the elder's name, phone, full address or notes.
/// </summary>
public record OpenJobDto(int Id, ServiceDto Service, string Status, DateTime ScheduledAt, string Area);

public record SosRequest([StringLength(300)] string? Message);

public record SosDto(int Id, int ElderId, string ElderName, string ElderPhone, string Address, string EmergencyContact,
    string Message, bool Resolved, DateTime CreatedAt);

/// <summary>CR-004: verify/revoke result. InProgressBookings need manual follow-up by operations.</summary>
public record CaregiverVerificationDto(UserDto User, int ReturnedToOpenBookings, int InProgressBookings);

public record AdminStatsDto(int Elders, int Caregivers, int PendingVerifications, int OpenBookings,
    int CompletedBookings, int ActiveSos, decimal Revenue);
