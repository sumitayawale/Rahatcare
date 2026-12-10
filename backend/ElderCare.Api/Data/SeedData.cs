using ElderCare.Api.Domain;

namespace ElderCare.Api.Data;

/// <summary>Demo data so the app can be shown to early users right away.</summary>
public static class SeedData
{
    public const string DemoPassword = "Demo@123";

    public static void Seed(AppDbContext db)
    {
        if (db.Services.Any()) return;

        db.Services.AddRange(
            new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Assisted Bath", Description = "Safe, dignified bathing support with a trained caregiver, including dressing afterwards.", DurationMinutes = 60, Price = 499 },
            new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bed Bath & Hygiene", Description = "Complete hygiene care for bed-ridden elders: sponge bath, oral care and changing linen.", DurationMinutes = 45, Price = 599 },
            new ServiceOffering { Category = ServiceCategory.Nursing, Name = "Nurse Home Visit", Description = "Qualified nurse checks vitals (BP, sugar, oxygen) and reviews medicines.", DurationMinutes = 30, Price = 699 },
            new ServiceOffering { Category = ServiceCategory.Nursing, Name = "Wound Care & Injection", Description = "Dressing changes, injections and post-surgery care by a registered nurse.", DurationMinutes = 45, Price = 899 },
            new ServiceOffering { Category = ServiceCategory.Nursing, Name = "12-Hour Nursing Shift", Description = "A nurse stays for 12 hours for close monitoring and medication.", DurationMinutes = 720, Price = 2499 },
            new ServiceOffering { Category = ServiceCategory.HelpingHand, Name = "Companion Walk & Chat", Description = "A friendly companion for a walk, conversation, reading or games.", DurationMinutes = 60, Price = 299 },
            new ServiceOffering { Category = ServiceCategory.HelpingHand, Name = "Errands & Groceries", Description = "Groceries, pharmacy pick-ups, bill payments and small household tasks.", DurationMinutes = 90, Price = 349 },
            new ServiceOffering { Category = ServiceCategory.HelpingHand, Name = "Doctor Visit Escort", Description = "Accompany the elder to a clinic or hospital and back home.", DurationMinutes = 180, Price = 799 }
        );

        var hash = BCrypt.Net.BCrypt.HashPassword(DemoPassword);
        db.Users.AddRange(
            new User { FullName = "Platform Admin", Email = "admin@eldercare.demo", Phone = "9000000001", PasswordHash = hash, Role = UserRole.Admin },
            new User { FullName = "Kamala Devi", Email = "elder@eldercare.demo", Phone = "9000000002", PasswordHash = hash, Role = UserRole.Elder, Address = "12 MG Road, Pune", EmergencyContact = "Ravi (son) 9000000099" },
            new User { FullName = "Anita Nurse", Email = "caregiver@eldercare.demo", Phone = "9000000003", PasswordHash = hash, Role = UserRole.Caregiver, Skills = "Bathing,Nursing,HelpingHand", Bio = "Registered nurse, 8 years of elder care experience.", IsVerified = true }
        );
        db.SaveChanges();
    }
}
