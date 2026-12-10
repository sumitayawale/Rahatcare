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
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();
        // CR-013: bounded lengths for address parts (match the request validation).
        foreach (var t in new[] { typeof(User), typeof(Booking) })
        {
            b.Entity(t).Property<string>(nameof(User.AddressLine)).HasMaxLength(AddressRules.LineMax);
            b.Entity(t).Property<string>(nameof(User.Locality)).HasMaxLength(AddressRules.PartMax);
            b.Entity(t).Property<string>(nameof(User.City)).HasMaxLength(AddressRules.PartMax);
            b.Entity(t).Property<string>(nameof(User.Pincode)).HasMaxLength(6);
        }
        b.Entity<User>().Ignore(u => u.SkillList);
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
