using ElderCare.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ElderCare.Tests;

/// <summary>CR-040: the app's database runs in WAL mode and every connection waits for a lock instead of failing.</summary>
public class SqliteSetupTests
{
    private sealed class PooledFactory : ApiFactory
    {
        public readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"eldercare-pooled-{Guid.NewGuid():N}.db");
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("ConnectionStrings:Default", $"Data Source={Path}"); // pooling on, as in production
        }
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            SqliteConnection.ClearAllPools();
            foreach (var f in new[] { Path, Path + "-wal", Path + "-shm" }) if (File.Exists(f)) File.Delete(f);
        }
    }

    private static async Task<(string Mode, long Timeout)> Pragmas(ApiFactory factory)
    {
        _ = factory.Browser(); // starts the host (DatabaseStartup runs)
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.OpenConnectionAsync();
        var mode = (await db.Database.SqlQueryRaw<string>("PRAGMA journal_mode").ToListAsync()).Single();
        var timeout = (await db.Database.SqlQueryRaw<long>("PRAGMA busy_timeout").ToListAsync()).Single();
        return (mode, timeout);
    }

    [SqliteOnlyFact]
    public async Task NonPooledConnections_UseWal_AndTheBusyTimeout()
    {
        using var factory = new ApiFactory(); // the test host uses Pooling=False
        Assert.Equal(("wal", (long)SqliteSetup.BusyTimeoutMs), await Pragmas(factory));
    }

    [SqliteOnlyFact]
    public async Task PooledConnections_UseWal_AndTheBusyTimeout_EveryTime()
    {
        using var factory = new PooledFactory();
        Assert.Equal(("wal", (long)SqliteSetup.BusyTimeoutMs), await Pragmas(factory));
        Assert.Equal(("wal", (long)SqliteSetup.BusyTimeoutMs), await Pragmas(factory)); // a reused pooled connection too
    }

    [SqliteOnlyFact]
    public void InMemoryDatabases_AreLeftAlone()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        Assert.Null(SqliteSetup.EnableWal(db, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance));
    }
}
