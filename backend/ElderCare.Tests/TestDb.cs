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
    public static string CreatePostgresDatabase(string prefix = "eldercare_test")
    {
        var name = $"{prefix}_{Guid.NewGuid():N}";
        using var admin = new NpgsqlConnection(PostgresServer);
        admin.Open();
        using var cmd = admin.CreateCommand();
        cmd.CommandText = $"CREATE DATABASE \"{name}\"";
        cmd.ExecuteNonQuery();
        return new NpgsqlConnectionStringBuilder(PostgresServer) { Database = name }.ConnectionString;
    }

    public static void DropPostgresDatabase(string connectionString)
    {
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        NpgsqlConnection.ClearAllPools();
        using var admin = new NpgsqlConnection(PostgresServer);
        admin.Open();
        using var cmd = admin.CreateCommand();
        cmd.CommandText = $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)";
        cmd.ExecuteNonQuery();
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
