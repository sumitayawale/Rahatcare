using ElderCare.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-044: which environment the app runs in, and the settings a hosted instance refuses to start with.
///   Development, Testing — a laptop / Codespaces / the automated tests. Anything goes (dev key, demo mode).
///   Demo                 — a hosted demo (scripts/demo.sh, the Azure demo). Like Production, except demo mode is allowed.
///   Production (and any other name, e.g. Staging) — real users. Demo mode is refused.
/// Every environment except Development / Testing also refuses a weak or known placeholder Jwt:Key, unsafe CORS origins,
/// demo mode on PostgreSQL (the production database), and — outside Demo — a database that holds demo accounts.
/// </summary>
public static class ProductionSafety
{
    public const string DemoEnvironment = "Demo";
    public const string TestingEnvironment = "Testing";

    /// <summary>Development or Testing: a developer's machine or the tests, never a hosted site.</summary>
    public static bool IsLocal(IHostEnvironment env) => env.IsDevelopment() || env.IsEnvironment(TestingEnvironment);

    /// <summary>Demo users and demo-login buttons are allowed only in Development, Testing and Demo.</summary>
    public static bool DemoModeAllowed(IHostEnvironment env) => IsLocal(env) || env.IsEnvironment(DemoEnvironment);

    /// <summary>Parts of placeholder keys from our own config and docs. A real key is random (openssl rand -base64 48).</summary>
    private static readonly string[] PlaceholderKeyParts =
        ["dev-only", "test-only", "change-me", "changeme", "not-for-prod", "placeholder", "your-key", "example"];

    /// <summary>
    /// The reasons this configuration must not run in this environment (empty = fine). With <paramref name="db"/> (after
    /// the schema check at startup), the database is checked too: outside Demo it must not hold any demo account.
    /// </summary>
    public static IReadOnlyList<string> Problems(IHostEnvironment env, IConfiguration config, AppDbContext? db = null)
    {
        var problems = new List<string>();
        if (IsLocal(env)) return problems;

        if (config.GetValue("Demo:Enabled", false) && !DemoModeAllowed(env))
            problems.Add($"Demo:Enabled is true in the {env.EnvironmentName} environment. Demo mode creates demo accounts with a " +
                         "published password, so it is refused outside Development and Demo. Set Demo__Enabled=false, or " +
                         $"ASPNETCORE_ENVIRONMENT={DemoEnvironment} for a hosted demo with demo data only.");

        if (config.GetValue("Demo:Enabled", false) && DatabaseConfig.ProviderFrom(config) == DatabaseProvider.PostgreSQL)
            problems.Add("Demo:Enabled is true with Database:Provider=PostgreSQL. PostgreSQL is the production database, and demo " +
                         "accounts (published password) must never be added to it. A hosted demo uses SQLite (the default); " +
                         "for PostgreSQL set Demo__Enabled=false.");

        if (db is not null && !DemoModeAllowed(env) && HasDemoAccounts(db))
            problems.Add($"The database holds the demo accounts created by demo mode (e.g. {SeedData.DemoEmails[1]}), which have a published " +
                         "password. A database that has held demo data must never be used for real users: start Production on a " +
                         "fresh, empty database (see docs/DEPLOY.md, 'Production safety').");

        var key = config["Jwt:Key"] ?? "";
        if (key.Length >= 32)
        {
            if (PlaceholderKeyParts.Any(p => key.Contains(p, StringComparison.OrdinalIgnoreCase)))
                problems.Add("Jwt:Key is a placeholder/development key. Set Jwt__Key to a new random value, e.g. `openssl rand -base64 48`.");
            else if (key.Distinct().Count() < 12)
                problems.Add("Jwt:Key is too simple (too few different characters). Set Jwt__Key to a random value, e.g. `openssl rand -base64 48`.");
        }

        foreach (var origin in config.GetSection("Cors:Origins").Get<string[]>() ?? [])
            if (!IsSafeOrigin(origin))
                problems.Add($"Cors:Origins entry '{origin}' is not allowed here: use the site's own https:// address " +
                             "(e.g. https://www.example.com), never *, http:// or localhost. Same-site setups need no entry at all.");
        return problems;
    }

    /// <summary>
    /// Any account created by the demo seed (its known emails, not just the domain, so that an account someone signed up
    /// with a look-alike address can't stop Production from starting).
    /// </summary>
    public static bool HasDemoAccounts(AppDbContext db) =>
        db.Users.AsNoTracking().Any(u => SeedData.DemoEmails.Contains(u.Email));

    /// <summary>Throws with every problem listed, so the operator can fix them all in one go.</summary>
    public static void EnsureSafe(IHostEnvironment env, IConfiguration config, AppDbContext? db = null)
    {
        var problems = Problems(env, config, db);
        if (problems.Count > 0)
            throw new InvalidOperationException("Unsafe configuration, the app will not start:\n - " + string.Join("\n - ", problems));
    }

    private static bool IsSafeOrigin(string origin) =>
        Uri.TryCreate(origin.Trim(), UriKind.Absolute, out var u)
        && u.Scheme == Uri.UriSchemeHttps
        && u.AbsolutePath == "/" && string.IsNullOrEmpty(u.Query) && string.IsNullOrEmpty(u.Fragment)
        && !u.IsLoopback && !u.Host.Contains('*');
}
