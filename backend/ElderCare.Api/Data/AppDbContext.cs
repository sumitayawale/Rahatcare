using ElderCare.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ServiceOffering> Services => Set<ServiceOffering>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<SosAlert> SosAlerts => Set<SosAlert>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();
        b.Entity<User>().Ignore(u => u.SkillList);
        b.Entity<User>().Property(u => u.Role).HasConversion<string>();
        b.Entity<ServiceOffering>().Property(s => s.Category).HasConversion<string>();
        b.Entity<ServiceOffering>().Property(s => s.Price).HasConversion<double>();
        b.Entity<Booking>().Property(x => x.Status).HasConversion<string>();
        b.Entity<Booking>().HasOne(x => x.Elder).WithMany().HasForeignKey(x => x.ElderId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Booking>().HasOne(x => x.Caregiver).WithMany().HasForeignKey(x => x.CaregiverId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Booking>().HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceOfferingId);
    }
}
