using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ElderCare.Api.Data;

/// <summary>CR-043: which database the app runs on. SQLite: tests, the demo and Codespaces. PostgreSQL: production.</summary>
public enum DatabaseProvider { Sqlite, PostgreSQL }

/// <summary>
/// CR-043: chooses the EF Core provider from configuration.
/// - <c>Database:Provider</c> = <c>Sqlite</c> (default) or <c>PostgreSQL</c>.
/// - <c>ConnectionStrings:Default</c> comes from the environment (<c>ConnectionStrings__Default</c>) — never from git.
///   SQLite falls back to a local file; PostgreSQL has no default and the app refuses to start without one.
/// Sensitive data logging stays off, so SQL logs never contain parameter values (personal data).
/// </summary>
public static class DatabaseConfig
{
    public static DatabaseProvider ProviderFrom(IConfiguration config)
    {
        var value = config["Database:Provider"];
        if (string.IsNullOrWhiteSpace(value)) return DatabaseProvider.Sqlite;
        return Enum.TryParse<DatabaseProvider>(value.Trim(), ignoreCase: true, out var p) && Enum.IsDefined(p)
            ? p
            : throw new InvalidOperationException($"Database:Provider must be Sqlite or PostgreSQL (it is \"{value}\").");
    }

    public static IServiceCollection AddAppDatabase(this IServiceCollection services, IConfiguration config)
    {
        var provider = ProviderFrom(config);
        var conn = config.GetConnectionString("Default");
        if (provider == DatabaseProvider.PostgreSQL)
        {
            if (!IsPostgresConnectionString(conn)) throw new InvalidOperationException(PostgresConnectionRequired);
            services.AddDbContext<AppDbContext, PostgresDbContext>(o => UsePostgres(o, conn!));
        }
        else
        {
            services.AddDbContext<AppDbContext>(o => UseSqlite(o, conn ?? "Data Source=eldercare.db"));
        }
        return services;
    }

    /// <remarks>The value is never included in the message: it holds the database password.</remarks>
    public const string PostgresConnectionRequired =
        "ConnectionStrings:Default is required for PostgreSQL: set ConnectionStrings__Default in the environment to a PostgreSQL " +
        "connection string (Host=…;Database=…;Username=…;Password=…). The SQLite default in appsettings.json is not used for PostgreSQL.";

    /// <summary>
    /// CR-043 review: a real PostgreSQL connection string — it names a server (Host= or Server=) and Npgsql can read it.
    /// The SQLite default shipped in appsettings.json ("Data Source=eldercare.db") is refused.
    /// </summary>
    public static bool IsPostgresConnectionString(string? conn)
    {
        if (string.IsNullOrWhiteSpace(conn) || !Regex.IsMatch(conn, @"(^|;)\s*(host|server)\s*=", RegexOptions.IgnoreCase)) return false;
        try { return !string.IsNullOrWhiteSpace(new NpgsqlConnectionStringBuilder(conn).Host); }
        catch (ArgumentException) { return false; }
    }

    public static DbContextOptionsBuilder UseSqlite(DbContextOptionsBuilder o, string conn) =>
        o.UseSqlite(conn).AddInterceptors(new SqliteBusyTimeoutInterceptor()); // CR-040: wait for a lock instead of failing at once

    public static DbContextOptionsBuilder UsePostgres(DbContextOptionsBuilder o, string conn) => o.UseNpgsql(conn);
}
