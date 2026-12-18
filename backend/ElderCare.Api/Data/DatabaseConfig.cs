using Microsoft.EntityFrameworkCore;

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
            if (string.IsNullOrWhiteSpace(conn))
                throw new InvalidOperationException("ConnectionStrings:Default is required for PostgreSQL (set ConnectionStrings__Default in the environment).");
            services.AddDbContext<AppDbContext, PostgresDbContext>(o => UsePostgres(o, conn));
        }
        else
        {
            services.AddDbContext<AppDbContext>(o => UseSqlite(o, conn ?? "Data Source=eldercare.db"));
        }
        return services;
    }

    public static DbContextOptionsBuilder UseSqlite(DbContextOptionsBuilder o, string conn) =>
        o.UseSqlite(conn).AddInterceptors(new SqliteBusyTimeoutInterceptor()); // CR-040: wait for a lock instead of failing at once

    public static DbContextOptionsBuilder UsePostgres(DbContextOptionsBuilder o, string conn) => o.UseNpgsql(conn);
}
