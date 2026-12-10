using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;

namespace ElderCare.Tests;

/// <summary>CR-010: migrations create the schema, match the model, and old EnsureCreated databases are detected.</summary>
public class MigrationTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;

    public MigrationTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    [Fact]
    public void Migrate_OnEmptyDatabase_AppliesEverything()
    {
        Assert.NotEmpty(_db.Database.GetMigrations());
        _db.Database.Migrate();
        Assert.Empty(_db.Database.GetPendingMigrations());
        Assert.Equal(_db.Database.GetMigrations(), _db.Database.GetAppliedMigrations());
    }

    /// <summary>
    /// EF 8 has no HasPendingModelChanges(), so compare the latest migration snapshot with the current model
    /// the same way `dotnet ef migrations add` does. A difference means someone changed the model without a migration.
    /// </summary>
    [Fact]
    public void ModelSnapshot_MatchesCurrentModel_NoMigrationMissing()
    {
        var snapshot = _db.GetService<IMigrationsAssembly>().ModelSnapshot?.Model;
        Assert.NotNull(snapshot);
        if (snapshot is IMutableModel mutable) snapshot = mutable.FinalizeModel();
        snapshot = _db.GetService<IModelRuntimeInitializer>().Initialize(snapshot);

        var differences = _db.GetService<IMigrationsModelDiffer>().GetDifferences(
            snapshot.GetRelationalModel(), _db.GetService<IDesignTimeModel>().Model.GetRelationalModel());
        Assert.Empty(differences);
    }

    [Fact]
    public async Task FullBookingFlow_WorksOnMigratedDatabase()
    {
        DatabaseStartup.Prepare(_db, migrateOnStartup: true, NullLogger.Instance);
        SeedData.Seed(_db);
        var elder = await _db.Users.SingleAsync(u => u.Email == "elder@rahatcare.demo");
        var cg = await _db.Users.SingleAsync(u => u.Email == "caregiver@rahatcare.demo");
        var service = await _db.Services.FirstAsync(s => s.Category == ServiceCategory.Bathing);
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero));
        var svc = new BookingService(_db, clock);

        var b = await svc.CreateAsync(elder.Id, new CreateBookingRequest(service.Id, clock.Now.UtcDateTime.AddDays(1), null, null, null, null, null));
        Assert.Equal(("12 MG Road", "Camp", "Pune", "411001"), (b.AddressLine, b.Locality, b.City, b.Pincode)); // seed data
        Assert.Equal("Camp, Pune", b.ToOpenJobDto().Area);
        Assert.Equal((599m, "INR"), (b.Price, b.Currency)); // CR-018: Assisted Bath, India launch price
        await svc.AcceptAsync(b.Id, cg.Id);
        clock.Now = new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero);
        await svc.StartAsync(b.Id, cg.Id);
        await svc.CompleteAsync(b.Id, cg.Id);
        b = await svc.RateAsync(b.Id, elder.Id, new RateBookingRequest(5, "Kind"));
        Assert.Equal(BookingStatus.Completed, b.Status);
        Assert.Equal(5, b.Rating);
    }

    [Fact]
    public void LegacyEnsureCreatedDatabase_IsDetected_WithClearMessage()
    {
        _db.Database.EnsureCreated(); // what versions before CR-010 did
        Assert.True(DatabaseStartup.IsLegacyEnsureCreatedDatabase(_db));
        var ex = Assert.Throws<DatabaseSetupException>(() => DatabaseStartup.Prepare(_db, migrateOnStartup: true, NullLogger.Instance));
        Assert.Contains("delete the eldercare.db file", ex.Message);
    }

    [Fact]
    public void PendingMigrations_WithoutAutoMigrate_RefuseToStart()
    {
        var ex = Assert.Throws<DatabaseSetupException>(() => DatabaseStartup.Prepare(_db, migrateOnStartup: false, NullLogger.Instance));
        Assert.Contains("pending migration", ex.Message);
        _db.Database.Migrate();
        DatabaseStartup.Prepare(_db, migrateOnStartup: false, NullLogger.Instance); // up to date: fine
        Assert.False(DatabaseStartup.IsLegacyEnsureCreatedDatabase(_db));
    }
}
