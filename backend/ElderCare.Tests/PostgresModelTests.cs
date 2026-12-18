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

    [Theory]
    [InlineData(null, DatabaseProvider.Sqlite)]
    [InlineData("", DatabaseProvider.Sqlite)]
    [InlineData("sqlite", DatabaseProvider.Sqlite)]
    [InlineData("PostgreSQL", DatabaseProvider.PostgreSQL)]
    [InlineData("postgresql", DatabaseProvider.PostgreSQL)]
    public void Provider_IsReadFromConfiguration(string? value, DatabaseProvider expected) =>
        Assert.Equal(expected, DatabaseConfig.ProviderFrom(Config(("Database:Provider", value))));

    [Fact]
    public void UnknownProvider_OrPostgresWithoutConnectionString_RefusesToStart()
    {
        Assert.Throws<InvalidOperationException>(() => DatabaseConfig.ProviderFrom(Config(("Database:Provider", "mysql"))));
        var ex = Assert.Throws<InvalidOperationException>(() =>
            new Microsoft.Extensions.DependencyInjection.ServiceCollection().AddAppDatabase(Config(("Database:Provider", "PostgreSQL"))));
        Assert.Contains("ConnectionStrings__Default", ex.Message);
    }

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value))).Build();
}
