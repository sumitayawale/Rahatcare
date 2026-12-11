using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ElderCare.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ServiceOffering> Services => Set<ServiceOffering>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<SosAlert> SosAlerts => Set<SosAlert>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CarePlan> CarePlans => Set<CarePlan>();
    public DbSet<CarePlanItem> CarePlanItems => Set<CarePlanItem>();
    public DbSet<PlanSubscription> PlanSubscriptions => Set<PlanSubscription>();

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
