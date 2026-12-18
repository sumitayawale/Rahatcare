using ElderCare.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace ElderCare.Tests;

/// <summary>
/// CR-043: checks that need no PostgreSQL server, so they run in every (SQLite) test run too: the PostgreSQL
/// migrations match the current model (nobody changed the model without adding a PostgreSQL migration), and the
/// provider setting is read strictly.
/// </summary>
public class PostgresModelTests
{
    [Fact]
    public void PostgresMigrations_MatchTheCurrentModel()
    {
        using var db = new PostgresDbContext(new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql("Host=localhost;Database=not_used").Options);
        Assert.NotEmpty(db.Database.GetMigrations());
        var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot?.Model;
        Assert.NotNull(snapshot);
        if (snapshot is IMutableModel mutable) snapshot = mutable.FinalizeModel();
        snapshot = db.GetService<IModelRuntimeInitializer>().Initialize(snapshot);
        var differences = db.GetService<IMigrationsModelDiffer>().GetDifferences(
            snapshot.GetRelationalModel(), db.GetService<IDesignTimeModel>().Model.GetRelationalModel());
        Assert.Empty(differences);
    }

    [Fact]
    public void SqliteAndPostgres_KeepSeparateMigrations()
    {
        using var sqlite = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=:memory:").Options);
        using var pg = new PostgresDbContext(new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql("Host=localhost;Database=not_used").Options);
        Assert.Empty(sqlite.Database.GetMigrations().Intersect(pg.Database.GetMigrations()));
        Assert.Contains(pg.Database.GetMigrations(), m => m.EndsWith("_InitialPostgres"));
    }

    /// <summary>CR-043 review: the frozen catalogue data of InitialPostgres still matches the catalogue the SQLite migrations add.</summary>
    [Fact]
    public void FrozenPostgresSeed_MatchesTheCatalogue()
    {
        var frozen = ElderCare.Api.Data.Migrations.Postgres.InitialPostgres.SeedSql.Select(s => s.ReplaceLineEndings("\n")).ToArray();
        var current = CatalogueSeedSql.Postgres().ToArray();
        Assert.True(frozen.SequenceEqual(current),
            "The service catalogue or care plan changed after the InitialPostgres migration froze it. Add a new data migration for BOTH " +
            "databases (SQLite and PostgreSQL) for the change, and update this test's expectations — never edit a released migration.");
    }

    [Theory]
    [InlineData(null, DatabaseProvider.Sqlite)]
    [InlineData("", DatabaseProvider.Sqlite)]
    [InlineData("sqlite", DatabaseProvider.Sqlite)]
    [InlineData("PostgreSQL", DatabaseProvider.PostgreSQL)]
    [InlineData("postgresql", DatabaseProvider.PostgreSQL)]
    public void Provider_IsReadFromConfiguration(string? value, DatabaseProvider expected) =>
        Assert.Equal(expected, DatabaseConfig.ProviderFrom(Config(("Database:Provider", value))));

    [Fact]
    public void UnknownProvider_RefusesToStart() =>
        Assert.Throws<InvalidOperationException>(() => DatabaseConfig.ProviderFrom(Config(("Database:Provider", "mysql"))));

    /// <summary>CR-043 review: PostgreSQL needs a real PostgreSQL connection string — never the shipped SQLite default.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Data Source=eldercare.db")]                   // the SQLite default in appsettings.json
    [InlineData("Data Source=/data/rahatcare.db;Pooling=False")]
    [InlineData("Database=rahatcare;Username=app;Password=secret-value")] // no server named
    public void Postgres_WithoutARealPostgresConnectionString_RefusesToStart_WithoutPrintingIt(string? conn)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new Microsoft.Extensions.DependencyInjection.ServiceCollection()
            .AddAppDatabase(Config(("Database:Provider", "PostgreSQL"), ("ConnectionStrings:Default", conn))));
        Assert.StartsWith("ConnectionStrings:Default is required for PostgreSQL", ex.Message);
        Assert.DoesNotContain("secret-value", ex.Message);
        if (conn is { Length: > 0 }) Assert.DoesNotContain(conn, ex.Message);
    }

    [Theory]
    [InlineData("Host=db.example;Database=rahatcare;Username=app;Password=x")]
    [InlineData("Server=db.example;Port=5432;Database=rahatcare;User Id=app;Password=x;SSL Mode=Require")]
    public void Postgres_WithAPostgresConnectionString_IsAccepted(string conn)
    {
        Assert.True(DatabaseConfig.IsPostgresConnectionString(conn));
        new Microsoft.Extensions.DependencyInjection.ServiceCollection()
            .AddAppDatabase(Config(("Database:Provider", "PostgreSQL"), ("ConnectionStrings:Default", conn))); // no throw
    }

    /// <summary>CR-043 review: the real host refuses to start too (the appsettings.json SQLite default is present there).</summary>
    [Fact]
    public void Host_WithPostgresProvider_AndOnlyTheShippedSqliteDefault_RefusesToStart()
    {
        using var factory = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("Database:Provider", "PostgreSQL");
            b.UseSetting("Jwt:Key", "test-only-jwt-key-0123456789abcdef-0123456789");
        });
        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("ConnectionStrings:Default is required for PostgreSQL", ex.ToString());
    }

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();
}
