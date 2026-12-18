using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ElderCare.Api.Data;

/// <summary>
/// CR-043: database errors that mean "try the same transaction again", on both providers.
/// - SQLite: SQLITE_BUSY / SQLITE_LOCKED (another writer held the lock beyond the busy timeout).
/// - PostgreSQL: 40001 serialization failure (two SERIALIZABLE transactions touched the same data — the loser must
///   retry; this is how PostgreSQL keeps "never exceed the plan allowance" safe) and 40P01 deadlock.
/// </summary>
public static class DbRetry
{
    public static bool IsTransient(Exception? ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is SqliteException { SqliteErrorCode: 5 or 6 } || e is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected })
                return true;
        return false;
    }

    /// <summary>Any database-level failure (used to turn it into a clean "try again" answer).</summary>
    public static bool IsDatabaseError(Exception ex) => ex is DbUpdateException or DbException || ex.InnerException is DbException;

    /// <summary>
    /// Runs a whole transaction again after a transient error (up to <paramref name="attempts"/> times, with a short
    /// growing pause), starting from a clean change tracker each time. Other errors are thrown at once.
    /// </summary>
    public static async Task<T> RunAsync<T>(AppDbContext db, Func<Task<T>> transaction, int attempts = 5)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return await transaction(); }
            catch (Exception ex) when (IsTransient(ex) && attempt < attempts)
            {
                db.ChangeTracker.Clear();
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt + Random.Shared.Next(0, 30)));
            }
        }
    }
}
