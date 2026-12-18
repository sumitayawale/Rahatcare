using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ElderCare.Api.Data;

/// <summary>
/// CR-040: SQLite settings for several requests writing at the same moment (e.g. browser tabs renewing the login).
/// - WAL journal mode (set once; it is stored in the database file): readers no longer block the writer and vice versa.
///   Fine on a local disk (the /data volume, Codespaces); NOT safe on network file systems — see docs/DEPLOY.md.
/// - A busy timeout on every connection (pooled or not): a writer that finds the database locked waits up to
///   <see cref="BusyTimeoutMs"/> instead of failing at once with "database is locked". This is SQLite's own busy handler,
///   so it also covers the step where Microsoft.Data.Sqlite does not retry by itself (finishing an INSERT … RETURNING).
/// </summary>
public static class SqliteSetup
{
    public const int BusyTimeoutMs = 15_000;

    /// <summary>Turns on WAL for a file database (no-op for in-memory databases and other providers). Returns the mode.</summary>
    public static string? EnableWal(AppDbContext db, ILogger logger)
    {
        if (!db.Database.IsSqlite()) return null;
        var source = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
        if (string.IsNullOrEmpty(source) || source == ":memory:" || source.Contains("mode=memory", StringComparison.OrdinalIgnoreCase)) return null;
        var mode = db.Database.SqlQueryRaw<string>("PRAGMA journal_mode=WAL").AsEnumerable().FirstOrDefault();
        if (!string.Equals(mode, "wal", StringComparison.OrdinalIgnoreCase))
            logger.LogWarning("SQLite could not switch to WAL journal mode (it reports {Mode})", mode);
        return mode;
    }
}

/// <summary>CR-040: sets PRAGMA busy_timeout each time a connection is opened (pooled connections included).</summary>
public sealed class SqliteBusyTimeoutInterceptor : DbConnectionInterceptor
{
    private static readonly string Sql = $"PRAGMA busy_timeout = {SqliteSetup.BusyTimeoutMs};";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => Apply(connection);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Apply(connection);
        return Task.CompletedTask;
    }

    private static void Apply(DbConnection connection)
    {
        if (connection is not SqliteConnection) return;
        using var cmd = connection.CreateCommand();
        cmd.CommandText = Sql;
        cmd.ExecuteNonQuery();
    }
}
