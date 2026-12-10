using ElderCare.Api.Domain;

namespace ElderCare.Api.Data;

/// <summary>
/// Demo users (only when Demo:Enabled is true) so the app can be shown right away:
/// an elder and a verified caregiver in Pune (India) and in Dubai (UAE), plus an admin if Demo:AdminPassword is set.
/// </summary>
public static class SeedData
{
    public const string DemoPassword = "Demo@123";

    /// <summary>
    /// Demo users only. The service catalogue is always present: it is inserted by the LaunchCatalogue migration.
    /// The demo admin is created only when Demo:AdminPassword is configured (never a well-known password).
    /// </summary>
    public static void Seed(AppDbContext db, string? adminPassword, ILogger logger)
    {
        if (db.Users.Any()) return;

        var hash = BCrypt.Net.BCrypt.HashPassword(DemoPassword);
        const string allSkills = "Bathing,Nursing,HelpingHand";
        if (string.IsNullOrWhiteSpace(adminPassword))
            logger.LogWarning("Demo mode is on but Demo:AdminPassword is not set, so no demo admin account was created.");
        else
            db.Users.Add(new User { FullName = "Platform Admin", Email = "admin@rahatcare.demo", Phone = "9000000001",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword), Role = UserRole.Admin, Country = Country.India });
        db.Users.AddRange(
            // India (Pune)
            new User { FullName = "Kamala Devi", Email = "elder@rahatcare.demo", Phone = "9000000002", PasswordHash = hash, Role = UserRole.Elder, Country = Country.India,
                AddressLine = "12 MG Road", Locality = "Camp", City = "Pune", Pincode = "411001", EmergencyContact = "Ravi (son) 9000000099" },
            new User { FullName = "Anita Nurse", Email = "caregiver@rahatcare.demo", Phone = "9000000003", PasswordHash = hash, Role = UserRole.Caregiver, Country = Country.India,
                Skills = allSkills, Bio = "Registered nurse, 8 years of elder care experience in Pune.", IsVerified = true },
            // UAE (Dubai)
            new User { FullName = "Mariam Ahmed", Email = "elder.dubai@rahatcare.demo", Phone = "+971 50 000 0002", PasswordHash = hash, Role = UserRole.Elder, Country = Country.UAE,
                AddressLine = "Villa 14, Street 7", Locality = "Al Barsha 2", City = "Dubai", EmergencyContact = "Omar (son) +971 50 000 0099" },
            new User { FullName = "Joseph Thomas", Email = "caregiver.dubai@rahatcare.demo", Phone = "+971 50 000 0003", PasswordHash = hash, Role = UserRole.Caregiver, Country = Country.UAE,
                Skills = allSkills, Bio = "DHA-licensed nurse, 6 years of home care experience in Dubai.", IsVerified = true }
        );
        db.SaveChanges();
    }
}
