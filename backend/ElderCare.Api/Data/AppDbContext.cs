using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ElderCare.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    /// <summary>CR-043: for <see cref="PostgresDbContext"/> (its own migrations, same model).</summary>
    protected AppDbContext(DbContextOptions options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<ServiceOffering> Services => Set<ServiceOffering>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<SosAlert> SosAlerts => Set<SosAlert>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CarePlan> CarePlans => Set<CarePlan>();
    public DbSet<CarePlanItem> CarePlanItems => Set<CarePlanItem>();
    public DbSet<PlanSubscription> PlanSubscriptions => Set<PlanSubscription>();
    public DbSet<CheckIn> CheckIns => Set<CheckIn>();                                    // CR-027
    public DbSet<MissedCheckInResolution> MissedCheckInResolutions => Set<MissedCheckInResolution>(); // CR-027
    public DbSet<CallbackRequest> CallbackRequests => Set<CallbackRequest>();            // CR-028
    public DbSet<MedicalInfo> MedicalInfos => Set<MedicalInfo>();                        // CR-029
    public DbSet<Medicine> Medicines => Set<Medicine>();                                 // CR-030
    public DbSet<MedicineDose> MedicineDoses => Set<MedicineDose>();                     // CR-030
    public DbSet<MedicineSchedule> MedicineSchedules => Set<MedicineSchedule>();         // CR-030 review
    public DbSet<ArrivalPhoto> ArrivalPhotos => Set<ArrivalPhoto>();                     // CR-031
    public DbSet<FavouriteCaregiver> FavouriteCaregivers => Set<FavouriteCaregiver>();   // CR-032

    /// <summary>
    /// CR-006: all times are stored as UTC. SQLite keeps no DateTimeKind, so values read back are marked Utc
    /// (JSON then carries a trailing "Z"); Local values are converted on the way in.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        c.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        c.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        // CR-019: managed elders have no email, so uniqueness applies to non-empty emails only.
        b.Entity<User>().HasIndex(u => u.Email).IsUnique().HasFilter("\"Email\" <> ''");
        b.Entity<User>().HasOne(u => u.ManagedBy).WithMany().HasForeignKey(u => u.ManagedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<User>().Property(u => u.CareNotes).HasMaxLength(500);
        b.Entity<Booking>().HasOne<User>().WithMany().HasForeignKey(x => x.BookedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Booking>().HasOne<PlanSubscription>().WithMany().HasForeignKey(x => x.PlanSubscriptionId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SosAlert>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId);
        b.Entity<SosAlert>().HasOne(x => x.RaisedBy).WithMany().HasForeignKey(x => x.RaisedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CarePlan>().Property(x => x.ElderCountry).HasConversion<string>().HasMaxLength(10);
        b.Entity<CarePlan>().Property(x => x.Price).HasConversion<double>();
        b.Entity<CarePlan>().Property(x => x.Currency).HasMaxLength(3);
        b.Entity<CarePlan>().HasIndex(x => x.Name).IsUnique();
        b.Entity<CarePlanItem>().HasOne<CarePlan>().WithMany(p => p.Items).HasForeignKey(x => x.CarePlanId);
        b.Entity<CarePlanItem>().HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceOfferingId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PlanSubscription>().Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
        b.Entity<PlanSubscription>().Property(x => x.Price).HasConversion<double>();
        b.Entity<PlanSubscription>().Property(x => x.Currency).HasMaxLength(3);
        b.Entity<PlanSubscription>().HasOne(x => x.FamilyUser).WithMany().HasForeignKey(x => x.FamilyUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PlanSubscription>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PlanSubscription>().HasOne(x => x.CarePlan).WithMany().HasForeignKey(x => x.CarePlanId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PlanSubscription>().HasIndex(x => new { x.ElderId, x.Status });
        // CR-013: bounded lengths for address parts (match the request validation).
        foreach (var t in new[] { typeof(User), typeof(Booking) })
        {
            b.Entity(t).Property<string>(nameof(User.AddressLine)).HasMaxLength(AddressRules.LineMax);
            b.Entity(t).Property<string>(nameof(User.Locality)).HasMaxLength(AddressRules.PartMax);
            b.Entity(t).Property<string>(nameof(User.City)).HasMaxLength(AddressRules.PartMax);
            b.Entity(t).Property<string>(nameof(User.Pincode)).HasMaxLength(6);
        }
        b.Entity<User>().Ignore(u => u.SkillList);
        b.Entity<User>().Property(u => u.SecurityStamp).HasMaxLength(64); // CR-011
        b.Entity<RefreshToken>().Property(t => t.SecurityStamp).HasMaxLength(64); // CR-011 review
        b.Entity<Booking>().Property(x => x.CancelledCaregiverName).HasMaxLength(100); // CR-016
        // CR-027
        b.Entity<CheckIn>().Property(x => x.LocalDate).HasMaxLength(10);
        b.Entity<CheckIn>().Property(x => x.ConfirmedByRole).HasConversion<string>().HasMaxLength(10);
        b.Entity<CheckIn>().HasIndex(x => new { x.ElderId, x.LocalDate }).IsUnique(); // once per local day
        b.Entity<CheckIn>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CheckIn>().HasOne(x => x.ConfirmedBy).WithMany().HasForeignKey(x => x.ConfirmedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MissedCheckInResolution>().Property(x => x.LocalDate).HasMaxLength(10);
        b.Entity<MissedCheckInResolution>().Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
        b.Entity<MissedCheckInResolution>().HasIndex(x => new { x.ElderId, x.LocalDate }).IsUnique();
        b.Entity<MissedCheckInResolution>().HasOne<User>().WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MissedCheckInResolution>().HasOne<User>().WithMany().HasForeignKey(x => x.ByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MissedCheckInResolution>().HasOne<SosAlert>().WithMany().HasForeignKey(x => x.SosAlertId).OnDelete(DeleteBehavior.Restrict);
        // CR-028: at most one open request per requester (also checked in the service).
        b.Entity<CallbackRequest>().Property(x => x.Reason).HasConversion<string>().HasMaxLength(10);
        b.Entity<CallbackRequest>().HasIndex(x => x.RequestedByUserId).IsUnique().HasFilter("\"DoneAt\" IS NULL");
        b.Entity<CallbackRequest>().HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CallbackRequest>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CallbackRequest>().HasOne<User>().WithMany().HasForeignKey(x => x.DoneByUserId).OnDelete(DeleteBehavior.Restrict);
        // CR-029: one Medical ID per elder; lengths match the request validation.
        b.Entity<MedicalInfo>().HasIndex(x => x.ElderId).IsUnique();
        b.Entity<MedicalInfo>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MedicalInfo>().Property(x => x.BloodGroup).HasConversion<string>().HasMaxLength(12);
        b.Entity<MedicalInfo>().Property(x => x.Allergies).HasMaxLength(MedicalLimits.Text);
        b.Entity<MedicalInfo>().Property(x => x.Conditions).HasMaxLength(MedicalLimits.Text);
        b.Entity<MedicalInfo>().Property(x => x.Medicines).HasMaxLength(MedicalLimits.Medicines);
        b.Entity<MedicalInfo>().Property(x => x.DoctorName).HasMaxLength(MedicalLimits.Name);
        b.Entity<MedicalInfo>().Property(x => x.DoctorPhone).HasMaxLength(MedicalLimits.Phone);
        b.Entity<MedicalInfo>().Property(x => x.InsuranceProvider).HasMaxLength(MedicalLimits.Name);
        b.Entity<MedicalInfo>().Property(x => x.InsurancePolicyNumber).HasMaxLength(MedicalLimits.Policy);
        b.Entity<MedicalInfo>().Property(x => x.Notes).HasMaxLength(MedicalLimits.Text);
        // CR-030
        b.Entity<Medicine>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Medicine>().Property(x => x.Name).HasMaxLength(MedicineLimits.Name);
        b.Entity<Medicine>().Property(x => x.Dose).HasMaxLength(MedicineLimits.Dose);
        b.Entity<Medicine>().Property(x => x.Times).HasMaxLength(MedicineLimits.MaxTimesPerDay * 6);
        b.Entity<Medicine>().Property(x => x.WithFood).HasConversion<string>().HasMaxLength(12);
        b.Entity<Medicine>().Property(x => x.StartDate).HasMaxLength(10);
        b.Entity<Medicine>().Property(x => x.EndDate).HasMaxLength(10);
        b.Entity<Medicine>().HasMany(x => x.Schedules).WithOne().HasForeignKey(x => x.MedicineId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MedicineSchedule>().Property(x => x.Times).HasMaxLength(MedicineLimits.MaxTimesPerDay * 6);
        b.Entity<MedicineSchedule>().Ignore(x => x.TimeList);
        b.Entity<MedicineSchedule>().HasIndex(x => new { x.MedicineId, x.EffectiveFrom });
        b.Entity<Medicine>().Property(x => x.Notes).HasMaxLength(MedicineLimits.Notes);
        b.Entity<Medicine>().Ignore(x => x.TimeList);
        b.Entity<Medicine>().HasIndex(x => x.ElderId);
        b.Entity<MedicineDose>().HasOne(x => x.Medicine).WithMany().HasForeignKey(x => x.MedicineId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<MedicineDose>().HasOne(x => x.MarkedBy).WithMany().HasForeignKey(x => x.MarkedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MedicineDose>().Property(x => x.LocalDate).HasMaxLength(10);
        b.Entity<MedicineDose>().Property(x => x.Time).HasMaxLength(5);
        b.Entity<MedicineDose>().Property(x => x.MarkedByRole).HasConversion<string>().HasMaxLength(10);
        b.Entity<MedicineDose>().HasIndex(x => new { x.MedicineId, x.LocalDate, x.Time }).IsUnique(); // one mark per dose
        b.Entity<MedicineDose>().HasIndex(x => new { x.ElderId, x.LocalDate });
        // CR-031: the selfie lives in its own table so booking queries never load it.
        b.Entity<ArrivalPhoto>().HasIndex(x => x.BookingId).IsUnique();
        b.Entity<ArrivalPhoto>().HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ArrivalPhoto>().Property(x => x.ContentType).HasMaxLength(20);
        b.Entity<ArrivalPhoto>().HasIndex(x => x.CreatedAt);
        // CR-032
        b.Entity<User>().Property(u => u.Gender).HasConversion<string>().HasMaxLength(16);
        // CR-038: structured emergency contact; the consent is kept with the contact it was given for.
        b.Entity<User>().Property(u => u.EmergencyContactName).HasMaxLength(100);
        b.Entity<User>().Property(u => u.EmergencyContactRelation).HasConversion<string>().HasMaxLength(12);
        b.Entity<User>().Property(u => u.EmergencyContactPhone).HasMaxLength(16);
        b.Entity<User>().Property(u => u.EmergencyContactConsentVersion).HasMaxLength(20);
        b.Entity<User>().Property(u => u.MessagesConsentVersion).HasMaxLength(20);
        b.Entity<Booking>().HasOne(x => x.PreferredCaregiver).WithMany().HasForeignKey(x => x.PreferredCaregiverId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<FavouriteCaregiver>().HasIndex(x => new { x.ElderId, x.CaregiverId }).IsUnique();
        b.Entity<FavouriteCaregiver>().HasOne<User>().WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<FavouriteCaregiver>().HasOne(x => x.Caregiver).WithMany().HasForeignKey(x => x.CaregiverId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<User>().Property(u => u.Role).HasConversion<string>();
        b.Entity<ServiceOffering>().Property(s => s.Category).HasConversion<string>();
        b.Entity<ServiceOffering>().Property(s => s.PriceInr).HasConversion<double>();
        b.Entity<ServiceOffering>().Property(s => s.PriceAed).HasConversion<double>();
        // CR-018
        b.Entity<User>().Property(u => u.Country).HasConversion<string>().HasMaxLength(10).HasDefaultValue(Country.India);
        b.Entity<Booking>().Property(x => x.Country).HasConversion<string>().HasMaxLength(10).HasDefaultValue(Country.India);
        b.Entity<Booking>().Property(x => x.Price).HasConversion<double>();
        b.Entity<Booking>().Property(x => x.Currency).HasMaxLength(3).HasDefaultValue(Money.Inr);
        b.Entity<Booking>().Property(x => x.Status).HasConversion<string>();
        b.Entity<Booking>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Booking>().HasOne(x => x.Caregiver).WithMany().HasForeignKey(x => x.CaregiverId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RefreshToken>().HasIndex(x => x.TokenHash).IsUnique();
        b.Entity<RefreshToken>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Booking>().HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceOfferingId);
    }
}

/// <summary>
/// CR-043: the same model on PostgreSQL. A separate context type only so that EF keeps a separate set of migrations
/// (Data/Migrations/Postgres) — SQLite migrations can't be reused (different column types). Services keep asking for
/// <see cref="AppDbContext"/>; Program registers this type behind it when Database:Provider is PostgreSQL.
/// </summary>
public class PostgresDbContext(DbContextOptions<PostgresDbContext> options) : AppDbContext(options);
