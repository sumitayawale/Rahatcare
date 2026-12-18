using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Data;

/// <summary>Thrown when the database cannot be used as-is; the message says exactly what to do.</summary>
public class DatabaseSetupException(string message) : Exception(message);

/// <summary>
/// CR-010: database schema is managed by EF Core migrations.
/// - Development (Database:MigrateOnStartup = true): pending migrations are applied at startup.
/// - Production (default false): migrations are applied as a release step with an idempotent SQL script;
///   the app refuses to start if the schema is behind, instead of failing later with SQL errors.
/// - A database created by the old EnsureCreated() (tables but no migrations history) is detected and reported.
/// </summary>
public static class DatabaseStartup
{
    public static void Prepare(AppDbContext db, bool migrateOnStartup, ILogger logger)
    {
        if (IsLegacyEnsureCreatedDatabase(db))
        {
            const string msg = "The database was created by an older version of RahatCare (before migrations) and cannot be upgraded. " +
                               "For local/demo databases: stop the app, delete the eldercare.db file (and eldercare.db-shm / -wal) and start again. " +
                               "There is no automatic upgrade path for these pre-launch databases.";
            logger.LogCritical("{Message}", msg);
            throw new DatabaseSetupException(msg);
        }

        // CR-040: WAL journal mode (stored in the file; a no-op once set, and for in-memory databases).
        SqliteSetup.EnableWal(db, logger);

        if (migrateOnStartup)
        {
            db.Database.Migrate();
            return;
        }

        var pending = db.Database.GetPendingMigrations().ToList();
        if (pending.Count > 0)
        {
            var msg = $"The database schema is out of date ({pending.Count} pending migration(s): {string.Join(", ", pending)}). " +
                      (db.Database.IsNpgsql()
                          ? "Apply them with the idempotent PostgreSQL script (see docs/DEPLOY.md, 'PostgreSQL (production, CR-043)'). "
                          : "Apply them with the release script (see README, 'Database migrations') or set Database:MigrateOnStartup=true. ") +
                      "Never set Database:MigrateOnStartup=true (or run in Development) against a production database.";
            logger.LogCritical("{Message}", msg);
            throw new DatabaseSetupException(msg);
        }
    }

    /// <summary>SQLite: application tables exist but __EFMigrationsHistory does not.</summary>
    public static bool IsLegacyEnsureCreatedDatabase(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return false;
        var tables = db.Database.SqlQueryRaw<string>(
                "SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name IN ('Users', '__EFMigrationsHistory')")
            .ToList();
        return tables.Contains("Users") && !tables.Contains("__EFMigrationsHistory");
    }
}
