using System.ComponentModel.DataAnnotations;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;

namespace ElderCare.Api.Dtos;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress] string Email,
    // CR-018: +91 / +971 or plain local digits (spaces and dashes allowed).
    [Required, RegularExpression(PhoneRules.Pattern, ErrorMessage = PhoneRules.Message)] string Phone,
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
    string? EmergencyContact,
    List<ServiceCategory>? Skills,
    string? Bio);

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record UserDto(int Id, string FullName, string Email, string Phone, string Role, string Country, string Currency,
    string AddressLine, string Locality, string City, string Pincode, string Address,
    string EmergencyContact, List<string> Skills, string Bio, bool IsVerified);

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
    [StringLength(500)] string? Notes);

public record RateBookingRequest([Range(1, 5)] int Rating, [StringLength(500)] string? Review);

/// <remarks>Address fields (and Notes, ElderPhone) are empty unless the viewer may see the elder's contact details (CR-002).</remarks>
/// <remarks>CR-018: Price is the amount agreed when the booking was made (later price changes don't alter it).</remarks>
public record BookingDto(int Id, ServiceDto Service, string Status, DateTime ScheduledAt, string Country, MoneyDto Price,
    string AddressLine, string Locality, string City, string Pincode, string Address, string Notes,
    int ElderId, string ElderName, string ElderPhone, int? CaregiverId, string? CaregiverName, string? CaregiverPhone,
    int? Rating, string Review, DateTime CreatedAt, DateTime? CompletedAt);

/// <summary>
/// CR-002: reduced view of an open request for caregivers who have not accepted it yet.
/// Only service, status, time and a coarse area; never the elder's name, phone, full address or notes.
/// </summary>
public record OpenJobDto(int Id, ServiceDto Service, string Status, DateTime ScheduledAt, string Area, MoneyDto Price);

public record SosRequest([StringLength(300)] string? Message);

public record SosDto(int Id, int ElderId, string ElderName, string ElderPhone, string Address, string EmergencyContact,
    string Message, bool Resolved, DateTime CreatedAt);

/// <summary>CR-004: verify/revoke result. InProgressBookings need manual follow-up by operations.</summary>
public record CaregiverVerificationDto(UserDto User, int ReturnedToOpenBookings, int InProgressBookings);

public record AdminStatsDto(int Elders, int Caregivers, int PendingVerifications, int OpenBookings,
    int CompletedBookings, int ActiveSos, List<MoneyDto> Revenue); // CR-018: revenue per currency

/// <summary>CR-020: public, non-sensitive settings the frontend needs.</summary>
public record AppConfigDto(bool DemoMode);
