using ElderCare.Api.Domain;

namespace ElderCare.Api.Data;

/// <summary>
/// Demo data (only when Demo:Enabled is true) so the app can be shown right away.
/// CR-018: launch catalogue with Sumit's approved INR / AED prices, and demo users in Pune (India) and Dubai (UAE).
/// </summary>
public static class SeedData
{
    public const string DemoPassword = "Demo@123";

    public static void Seed(AppDbContext db)
    {
        if (db.Services.Any()) return;

        db.Services.AddRange(
            Svc(ServiceCategory.Bathing, "Assisted Bath", "Safe, dignified bathing support with a trained caregiver, including dressing afterwards.", 60, 599, 129),
            Svc(ServiceCategory.Bathing, "Bed Bath & Hygiene", "Complete hygiene care for bed-ridden elders: sponge bath, oral care and changing linen.", 45, 699, 149),
            Svc(ServiceCategory.Nursing, "Nurse Home Visit (vitals & medicines)", "Qualified nurse checks vitals (BP, sugar, oxygen) and reviews medicines.", 30, 799, 199),
            Svc(ServiceCategory.Nursing, "Wound Care & Injection", "Dressing changes, injections and post-surgery care by a registered nurse.", 45, 999, 249),
            // Non-medical attendant (help with daily activities, not clinical care) -> Helping Hand, not Nursing.
            Svc(ServiceCategory.HelpingHand, "Attendant 12-Hour Shift", "A trained attendant stays for 12 hours to help with meals, mobility, toileting and company. No medical care.", 720, 899, 450),
            Svc(ServiceCategory.Nursing, "12-Hour Nursing Shift", "A nurse stays for 12 hours for close monitoring and medication.", 720, 1499, 1200),
            Svc(ServiceCategory.HelpingHand, "Companion Walk & Chat", "A friendly companion for a walk, conversation, reading or games.", 60, 349, 59),
            Svc(ServiceCategory.HelpingHand, "Errands & Groceries", "Groceries, pharmacy pick-ups, bill payments and small household tasks.", 90, 399, 79),
            Svc(ServiceCategory.HelpingHand, "Doctor Visit Escort", "Accompany the elder to a clinic or hospital and back home.", 180, 899, 199)
        );

        var hash = BCrypt.Net.BCrypt.HashPassword(DemoPassword);
        const string allSkills = "Bathing,Nursing,HelpingHand";
        db.Users.AddRange(
            new User { FullName = "Platform Admin", Email = "admin@rahatcare.demo", Phone = "9000000001", PasswordHash = hash, Role = UserRole.Admin, Country = Country.India },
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

    private static ServiceOffering Svc(ServiceCategory c, string name, string description, int minutes, decimal inr, decimal aed) =>
        new() { Category = c, Name = name, Description = description, DurationMinutes = minutes, PriceInr = inr, PriceAed = aed };
}
