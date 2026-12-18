using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-044: one-time creation of the first admin account on a real (non-demo) database:
///   FirstAdmin__Email=… FirstAdmin__Password=… dotnet ElderCare.Api.dll --create-admin
/// The email and password are read only from environment variables (never from the command line, so they are not kept in
/// shell history or process lists). The command creates the account and exits; it never starts the website, and there is
/// no HTTP endpoint that creates an admin. It refuses when an admin already exists, unless FirstAdmin__AllowAdditional=true,
/// and on any database that holds demo accounts (use a fresh database). The check and the insert are one serializable
/// transaction, so runs at the same moment create exactly one admin.
/// Nothing about the password is ever printed or logged.
/// </summary>
public static class FirstAdminSetup
{
    public const string CommandFlag = "--create-admin";
    public const string EmailVariable = "FirstAdmin__Email";
    public const string PasswordVariable = "FirstAdmin__Password";
    public const string NameVariable = "FirstAdmin__FullName";
    public const string AllowAdditionalVariable = "FirstAdmin__AllowAdditional";
    public const int MinPasswordLength = 14;
    /// <summary>BCrypt uses only the first 72 bytes of a password; longer ones would silently be cut.</summary>
    public const int MaxPasswordBytes = 72;

    public record Result(bool Created, string Message);

    /// <param name="env">Reads an environment variable (Environment.GetEnvironmentVariable; replaceable in tests).</param>
    public static async Task<Result> RunAsync(AppDbContext db, Func<string, string?> env)
    {
        var email = env(EmailVariable)?.Trim().ToLowerInvariant() ?? "";
        var password = env(PasswordVariable) ?? "";
        var name = env(NameVariable)?.Trim();
        if (string.IsNullOrEmpty(name)) name = "Platform Admin";
        var allowAdditional = string.Equals(env(AllowAdditionalVariable)?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        if (email.Length == 0 || password.Length == 0)
            return new(false, $"Set the {EmailVariable} and {PasswordVariable} environment variables (not command-line arguments), then run again.");
        if (email.Length > 200 || !new EmailAddressAttribute().IsValid(email) || email.EndsWith(SeedData.DemoEmailDomain, StringComparison.Ordinal))
            return new(false, $"{EmailVariable} is not a valid email address for a real admin account.");
        if (name.Length > 100)
            return new(false, $"{NameVariable} must be 100 characters or fewer.");
        if (PasswordProblem(password, email) is { } problem)
            return new(false, $"{PasswordVariable} is not strong enough: {problem}");

        var hash = BCrypt.Net.BCrypt.HashPassword(password); // slow: outside the transaction
        try
        {
            // Serializable: SQLite takes the write lock at BEGIN (one run at a time); PostgreSQL makes all but one of the
            // runs fail with a serialization error, and DbRetry runs them again — they then see the new admin and refuse.
            return await DbRetry.RunAsync(db, async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                if (await db.Users.AnyAsync(u => u.Email.EndsWith(SeedData.DemoEmailDomain)))
                    return new Result(false, $"This database holds demo accounts ({SeedData.DemoEmailDomain}), so nothing was changed. " +
                                             "A database that has held demo data must never be used for real users: use a fresh, empty database.");
                // Demo admins never count (a database with demo accounts is refused above anyway).
                if (!allowAdditional && await db.Users.AnyAsync(u => u.Role == UserRole.Admin && !u.Email.EndsWith(SeedData.DemoEmailDomain)))
                    return new Result(false, "An admin account already exists, so nothing was changed. To add another admin on purpose, " +
                                             $"also set {AllowAdditionalVariable}=true for this one run.");
                if (await db.Users.AnyAsync(u => u.Email == email))
                    return new Result(false, "An account with this email already exists, so nothing was changed. Use a different email address.");

                db.Users.Add(new User
                {
                    FullName = name, Email = email, Role = UserRole.Admin, Country = Country.India, PasswordHash = hash,
                });
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                return new Result(true, "The admin account was created. Remove the FirstAdmin__* variables now, then log in on the website.");
            });
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 }
                                           || ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            // Another run created the same email at the same moment.
            return new(false, "An account with this email already exists, so nothing was changed. Use a different email address.");
        }
    }

    /// <summary>Why the password is too weak, or null when it is strong enough.</summary>
    public static string? PasswordProblem(string password, string email)
    {
        if (password.Length < MinPasswordLength) return $"use at least {MinPasswordLength} characters.";
        if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes) return $"use at most {MaxPasswordBytes} bytes (about {MaxPasswordBytes} letters).";
        if (password.Trim() != password) return "it must not start or end with a space.";
        var kinds = new[] { password.Any(char.IsLower), password.Any(char.IsUpper), password.Any(char.IsDigit),
            password.Any(c => !char.IsLetterOrDigit(c)) }.Count(k => k);
        if (kinds < 3) return "mix at least three of: lower-case letters, capital letters, numbers, symbols.";
        if (password.Distinct().Count() < 8) return "use more different characters.";
        var local = email.Split('@')[0];
        if (local.Length >= 4 && password.Contains(local, StringComparison.OrdinalIgnoreCase)) return "it must not contain the email name.";
        if (password.Contains("rahatcare", StringComparison.OrdinalIgnoreCase) || password.Contains("password", StringComparison.OrdinalIgnoreCase)
            || password.Contains(SeedData.DemoPassword, StringComparison.OrdinalIgnoreCase))
            return "it must not contain easy-to-guess words such as the app name or 'password'.";
        return null;
    }
}
