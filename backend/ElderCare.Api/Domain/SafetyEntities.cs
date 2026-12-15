namespace ElderCare.Api.Domain;

// ---------- CR-027: daily "I'm OK" check-in ----------

/// <summary>One confirmation per elder per local day (unique index on ElderId + LocalDate).</summary>
public class CheckIn
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    /// <summary>The elder's local calendar date, "yyyy-MM-dd" (CareCalendar).</summary>
    public string LocalDate { get; set; } = "";
    /// <summary>Who confirmed: the elder, their family member, or the caregiver on a visit.</summary>
    public int ConfirmedByUserId { get; set; }
    public User? ConfirmedBy { get; set; }
    public UserRole ConfirmedByRole { get; set; }
    public DateTime CreatedAt { get; set; }
}

public enum MissedCheckInAction { CalledAllFine, EscalatedToSos }

/// <summary>The team's answer to a missed check-in for one elder and local day (closes the alert).</summary>
public class MissedCheckInResolution
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public string LocalDate { get; set; } = "";
    public MissedCheckInAction Action { get; set; }
    public int ByUserId { get; set; }
    public int? SosAlertId { get; set; }
    public DateTime CreatedAt { get; set; }
}

// ---------- CR-028: "Please call me" ----------

public enum CallbackReason { BookVisit, Question, Other }

/// <summary>A request for the team to phone the requester (an elder, or a family member — optionally about a parent).</summary>
public class CallbackRequest
{
    public int Id { get; set; }
    public int RequestedByUserId { get; set; }
    public User? RequestedBy { get; set; }
    /// <summary>The managed parent the family member is calling about (null = about themselves / general).</summary>
    public int? ElderId { get; set; }
    public User? Elder { get; set; }
    public CallbackReason Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DoneAt { get; set; }
    public int? DoneByUserId { get; set; }
}

// ---------- CR-029: Medical ID (sensitive health data: never logged, never in URLs) ----------

public enum BloodGroup { Unknown, APositive, ANegative, BPositive, BNegative, ABPositive, ABNegative, OPositive, ONegative }

public class MedicalInfo
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    public BloodGroup BloodGroup { get; set; }
    public string Allergies { get; set; } = "";
    public string Conditions { get; set; } = "";
    /// <summary>Free text for now (one per line); CR-030 adds structured medicines.</summary>
    public string Medicines { get; set; } = "";
    public string DoctorName { get; set; } = "";
    public string DoctorPhone { get; set; } = "";
    public string InsuranceProvider { get; set; } = "";
    public string InsurancePolicyNumber { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}

/// <summary>CR-029: field lengths (database and request validation).</summary>
public static class MedicalLimits
{
    public const int Text = 500;
    public const int Medicines = 1000;
    public const int Name = 100;
    public const int Phone = 30;
    public const int Policy = 50;
}
