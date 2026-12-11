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
        SeedData.Seed(_db, adminPassword: null, NullLogger.Instance);
        var elder = await _db.Users.SingleAsync(u => u.Email == "elder@rahatcare.demo");
        var cg = await _db.Users.SingleAsync(u => u.Email == "caregiver@rahatcare.demo");
        var service = await _db.Services.SingleAsync(s => s.Name == "Assisted Bath"); // from the LaunchCatalogue migration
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

    // ---------- CR-018 reviewer fixes 3 and 6: catalogue as migration data ----------

    [Fact]
    public async Task Migrate_InsertsApprovedCatalogue_WhenServicesEmpty()
    {
        _db.Database.Migrate();
        var services = await _db.Services.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        Assert.Equal(9, services.Count);
        foreach (var c in ElderCare.Api.Data.Migrations.LaunchCatalogue.Catalogue)
        {
            var s = services.Single(x => x.Name == c.Name);
            Assert.Equal((c.Category, c.Minutes, c.Inr, c.Aed, true), (s.Category.ToString(), s.DurationMinutes, s.PriceInr, s.PriceAed, s.IsActive));
        }
        Assert.Equal(ServiceCategory.HelpingHand, services.Single(s => s.Name == "Attendant 12-Hour Shift").Category);
    }

    [Fact]
    public async Task Migrate_ExistingServices_GetApprovedAedPrices_AndNoDuplicates()
    {
        // A database that stopped at CountriesAndPrices with the old MVP catalogue (AED defaulted to 0).
        var migrator = _db.GetService<IMigrator>();
        var beforeCatalogue = _db.Database.GetMigrations().Single(m => m.EndsWith("_CountriesAndPrices"));
        migrator.Migrate(beforeCatalogue);
        _db.Database.ExecuteSqlRaw("""
            INSERT INTO "Services" ("Category","Name","Description","DurationMinutes","PriceInr","PriceAed","IsActive") VALUES
              ('Bathing','Assisted Bath','d',60,499,0,1),
              ('Nursing','Nurse Home Visit','d',30,699,0,1),
              ('HelpingHand','Custom Service','d',30,100,0,1);
            """);

        // Up to the catalogue migration only: this old catalogue lacks the care plan's services (see the guard test below).
        migrator.Migrate(_db.Database.GetMigrations().Single(m => m.EndsWith("_LaunchCatalogue")));

        var services = await _db.Services.AsNoTracking().ToListAsync();
        Assert.Equal(3, services.Count); // the catalogue is not added on top of existing services
        Assert.Equal((499m, 129m), services.Where(s => s.Name == "Assisted Bath").Select(s => (s.PriceInr, s.PriceAed)).Single());
        Assert.Equal(199m, services.Single(s => s.Name == "Nurse Home Visit").PriceAed);
        Assert.Equal(0m, services.Single(s => s.Name == "Custom Service").PriceAed); // unknown names are untouched
    }

    /// <summary>CR-019 review: the plan is never created without one of its services; the migration stops with a clear message.</summary>
    [Fact]
    public async Task FamilyCarePlans_FailsClearly_WhenAPlanServiceIsMissing_ThenSucceedsOnceRestored()
    {
        var migrator = _db.GetService<IMigrator>();
        migrator.Migrate(_db.Database.GetMigrations().Single(m => m.EndsWith("_LaunchCatalogue")));
        _db.Database.ExecuteSqlRaw("""UPDATE "Services" SET "Name" = 'Companion Visit' WHERE "Name" = 'Companion Walk & Chat';""");

        var ex = Assert.ThrowsAny<Exception>(() => _db.Database.Migrate());
        Assert.Contains("Care plan setup failed: the service \"Companion Walk & Chat\" was not found", ex.Message);
        Assert.DoesNotContain(_db.Database.GetAppliedMigrations(), m => m.EndsWith("_FamilyCarePlans")); // rolled back

        _db.Database.ExecuteSqlRaw("""UPDATE "Services" SET "Name" = 'Companion Walk & Chat' WHERE "Name" = 'Companion Visit';""");
        _db.Database.Migrate();
        var plan = await _db.CarePlans.Include(p => p.Items).ThenInclude(i => i.Service).SingleAsync();
        Assert.Equal(new[] { "Companion Walk & Chat", "Nurse Home Visit (vitals & medicines)" },
            plan.Items.Select(i => i.Service!.Name).Order().ToArray());
    }
}
