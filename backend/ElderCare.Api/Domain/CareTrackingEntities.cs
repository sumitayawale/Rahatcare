namespace ElderCare.Api.Domain;

// ---------- CR-030: medicine reminders (sensitive health data: never logged, never in URLs beyond ids) ----------

public enum WithFood { Any, BeforeFood, AfterFood }

/// <summary>A medicine an elder takes on a schedule (local times of day in the elder's zone).</summary>
public class Medicine
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public User? Elder { get; set; }
    public string Name { get; set; } = "";
    public string Dose { get; set; } = "";
    /// <summary>Local times "HH:mm", comma separated and sorted, e.g. "08:00,20:00".</summary>
    public string Times { get; set; } = "";
    public WithFood WithFood { get; set; }
    /// <summary>Local dates "yyyy-MM-dd" (elder's zone). EndDate inclusive; null = ongoing.</summary>
    public string StartDate { get; set; } = "";
    public string? EndDate { get; set; }
    public string Notes { get; set; } = "";
    public bool Active { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    /// <summary>
    /// Batch B review: every change of times or on/off adds a version, effective from that moment. Each day uses the
    /// version(s) valid on it, so editing times or switching a medicine off and on never rewrites earlier history.
    /// </summary>
    public List<MedicineSchedule> Schedules { get; set; } = [];

    public IEnumerable<string> TimeList => Times.Split(',', StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>A version of a medicine's schedule: its times and whether it is taken, from EffectiveFrom (UTC) on.</summary>
public class MedicineSchedule
{
    public int Id { get; set; }
    public int MedicineId { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public string Times { get; set; } = "";
    public bool Active { get; set; } = true;

    public IEnumerable<string> TimeList => Times.Split(',', StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>A dose marked as taken / given (one per medicine, local date and time slot).</summary>
public class MedicineDose
{
    public int Id { get; set; }
    public int MedicineId { get; set; }
    public Medicine? Medicine { get; set; }
    public int ElderId { get; set; }
    public string LocalDate { get; set; } = "";
    public string Time { get; set; } = "";
    public DateTime TakenAt { get; set; }
    public int MarkedByUserId { get; set; }
    public User? MarkedBy { get; set; }
    public UserRole MarkedByRole { get; set; }
}

public static class MedicineLimits
{
    public const int Name = 100;
    public const int Dose = 100;
    public const int Notes = 300;
    public const int MaxTimesPerDay = 6;
}

// ---------- CR-031: caregiver arrival selfie (deleted after the retention period) ----------

public class ArrivalPhoto
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int CaregiverId { get; set; }
    public string ContentType { get; set; } = "image/jpeg";
    public byte[] Data { get; set; } = [];
    public DateTime CreatedAt { get; set; }
}

// ---------- CR-032: favourite caregivers ----------

/// <summary>An elder's ❤️ favourite among caregivers who completed a visit for them.</summary>
public class FavouriteCaregiver
{
    public int Id { get; set; }
    public int ElderId { get; set; }
    public int CaregiverId { get; set; }
    public User? Caregiver { get; set; }
    public DateTime CreatedAt { get; set; }
}
