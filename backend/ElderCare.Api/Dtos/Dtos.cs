using System.ComponentModel.DataAnnotations;
using ElderCare.Api.Domain;

namespace ElderCare.Api.Dtos;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, Phone] string Phone,
    [Required, StringLength(100, MinimumLength = 6)] string Password,
    [Required] UserRole Role,
    string? Address,
    string? EmergencyContact,
    List<ServiceCategory>? Skills,
    string? Bio);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record UserDto(int Id, string FullName, string Email, string Phone, string Role, string Address,
    string EmergencyContact, List<string> Skills, string Bio, bool IsVerified);

public record AuthResponse(string Token, UserDto User);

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

public record SosRequest([StringLength(300)] string? Message);

public record SosDto(int Id, int ElderId, string ElderName, string ElderPhone, string Address, string EmergencyContact,
    string Message, bool Resolved, DateTime CreatedAt);

public record AdminStatsDto(int Elders, int Caregivers, int PendingVerifications, int OpenBookings,
    int CompletedBookings, int ActiveSos, decimal Revenue);
