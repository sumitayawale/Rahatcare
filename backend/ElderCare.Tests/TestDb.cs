using ElderCare.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace ElderCare.Tests;

/// <summary>
/// CR-043: the test suite runs on SQLite (default) or on a real PostgreSQL server:
///   ELDERCARE_TEST_DB=postgres ELDERCARE_TEST_PG="Host=127.0.0.1;Username=…;Password=…" dotnet test
/// The PostgreSQL user needs CREATEDB: every test class gets its own new, empty database, dropped afterwards.
/// No connection string is stored in the repository.
/// </summary>
public static class TestDb
{
    public static bool IsPostgres =>
        string.Equals(Environment.GetEnvironmentVariable("ELDERCARE_TEST_DB"), "postgres", StringComparison.OrdinalIgnoreCase);

    public static string PostgresServer =>
        Environment.GetEnvironmentVariable("ELDERCARE_TEST_PG")
        ?? throw new InvalidOperationException("Set ELDERCARE_TEST_PG to a PostgreSQL connection string (user with CREATEDB) to run the tests on PostgreSQL.");

    /// <summary>A private database for one test class: SQLite in memory, or a fresh PostgreSQL database.</summary>
    public static TestConnection InMemory() => new();

    /// <summary>Creates a new PostgreSQL database and returns its connection string.</summary>
    private static readonly object CreateLock = new();

    /// <remarks>
    /// CR-043 review: CREATE DATABASE copies template1, and PostgreSQL refuses two copies at the same moment
    /// (55006 "source database is being accessed by other users"). Test classes run in parallel, so creation is
    /// serialised in this process and retried a few times if another process is copying at the same moment.
    /// </remarks>
    public static string CreatePostgresDatabase(string prefix = "eldercare_test")
    {
        SweepOld();
        var name = $"{prefix}_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}"; // ≤ 63 characters; the time is for the sweep
        lock (CreateLock)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var admin = new NpgsqlConnection(PostgresServer);
                    admin.Open();
                    using var cmd = admin.CreateCommand();
                    cmd.CommandText = $"CREATE DATABASE \"{name}\"";
                    cmd.ExecuteNonQuery();
                    break;
                }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ObjectInUse && attempt < 10)
                {
                    Thread.Sleep(100 * attempt);
                }
            }
        }
        return new NpgsqlConnectionStringBuilder(PostgresServer) { Database = name }.ConnectionString;
    }

    /// <remarks>
    /// CR-043 review: WITH (FORCE) cannot end an autovacuum worker that happens to be on the database (42501 for a
    /// non-superuser), and another drop/copy may be running (55006). Such a moment is retried; if it still fails, the
    /// test is not failed for it — the database is left and removed by the next run's sweep (<see cref="SweepOld"/>).
    /// </remarks>
    public static void DropPostgresDatabase(string connectionString)
    {
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        NpgsqlConnection.ClearAllPools();
        for (var attempt = 1; attempt <= 10; attempt++)
        {
            try
            {
                using var admin = new NpgsqlConnection(PostgresServer);
                admin.Open();
                using var cmd = admin.CreateCommand();
                cmd.CommandText = $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)";
                cmd.ExecuteNonQuery();
                return;
            }
            catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.InsufficientPrivilege or PostgresErrorCodes.ObjectInUse)
            {
                Thread.Sleep(200 * attempt);
            }
        }
    }

    private static int _swept;

    /// <summary>Drops test databases older than an hour, left by an interrupted run (once per test process).</summary>
    public static void SweepOld()
    {
        if (Interlocked.Exchange(ref _swept, 1) == 1) return;
        try
        {
            using var admin = new NpgsqlConnection(PostgresServer);
            admin.Open();
            var old = new List<string>();
            var cutoff = DateTime.UtcNow.AddHours(-1).ToString("yyyyMMddHHmmss");
            using (var q = admin.CreateCommand())
            {
                q.CommandText = "SELECT datname FROM pg_database WHERE datname LIKE 'eldercare\\_test\\_%'";
                using var r = q.ExecuteReader();
                while (r.Read()) old.Add(r.GetString(0));
            }
            // names are eldercare_test_<yyyyMMddHHmmss>_<guid>: older than an hour = left by an interrupted run
            old = old.Where(n => n.Split('_') is [_, _, var stamp, _] && stamp.Length == 14 && string.CompareOrdinal(stamp, cutoff) < 0).ToList();
            foreach (var name in old)
            {
                using var drop = admin.CreateCommand();
                drop.CommandText = $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)";
                try { drop.ExecuteNonQuery(); } catch (PostgresException) { /* still in use: next time */ }
            }
        }
        catch (PostgresException) { /* the sweep is best effort */ }
    }

    /// <summary>A context on <paramref name="connectionString"/> for the provider under test (PostgresDbContext on PostgreSQL).</summary>
    public static AppDbContext NewContext(string connectionString, params IInterceptor[] interceptors) => IsPostgres
        ? new PostgresDbContext(new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql(connectionString).AddInterceptors(interceptors).Options)
        : new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).AddInterceptors(interceptors).Options);

    /// <summary>A file database for tests that need several connections at once (SQLite file / PostgreSQL database).</summary>
    public sealed class SharedDatabase : IDisposable
    {
        private readonly string _sqlitePath = Path.Combine(Path.GetTempPath(), $"eldercare-shared-{Guid.NewGuid():N}.db");
        public string ConnectionString { get; }

        public SharedDatabase(string sqliteExtra = "")
        {
            ConnectionString = IsPostgres ? CreatePostgresDatabase() : $"Data Source={_sqlitePath}{sqliteExtra}";
        }

        public AppDbContext NewContext(params IInterceptor[] interceptors) => TestDb.NewContext(ConnectionString, interceptors);

        public void Dispose()
        {
            if (IsPostgres) { DropPostgresDatabase(ConnectionString); return; }
            SqliteConnection.ClearAllPools();
            foreach (var f in new[] { _sqlitePath, _sqlitePath + "-wal", _sqlitePath + "-shm", _sqlitePath + "-journal" })
                if (File.Exists(f)) File.Delete(f);
        }
    }
}

/// <summary>
/// Drop-in for the old "SQLite :memory: connection kept open for the test": on SQLite all contexts share that one
/// connection; on PostgreSQL each context connects to the test class's own database.
/// </summary>
public sealed class TestConnection : IDisposable
{
    private readonly SqliteConnection? _sqlite;
    private string? _postgres;

    public TestConnection()
    {
        if (!TestDb.IsPostgres) _sqlite = new SqliteConnection("Data Source=:memory:");
    }

    public void Open()
    {
        if (_sqlite is not null) _sqlite.Open();
        else _postgres ??= TestDb.CreatePostgresDatabase();
    }

    public AppDbContext NewContext(params IInterceptor[] interceptors) => _sqlite is not null
        ? new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_sqlite).AddInterceptors(interceptors).Options)
        : TestDb.NewContext(_postgres ?? throw new InvalidOperationException("Open() first"), interceptors);

    public void Dispose()
    {
        _sqlite?.Dispose();
        if (_postgres is not null) TestDb.DropPostgresDatabase(_postgres);
    }
}

/// <summary>CR-043: a test about SQLite itself (migration history, WAL pragmas): skipped when the suite runs on PostgreSQL.</summary>
public sealed class SqliteOnlyFactAttribute : FactAttribute
{
    public SqliteOnlyFactAttribute() { if (TestDb.IsPostgres) Skip = "SQLite-specific (this run uses PostgreSQL)"; }
}
