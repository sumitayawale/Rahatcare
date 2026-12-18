using ElderCare.Api.Domain;
using ElderCare.Api.Services;

namespace ElderCare.Api.Data;

/// <summary>
/// Demo users (only when Demo:Enabled is true) so the app can be shown right away:
/// an elder and a verified caregiver in Pune (India) and in Dubai (UAE), a Dubai family member with a managed mother in Pune
/// on the India care plan (CR-019), plus an admin if Demo:AdminPassword is set.
/// </summary>
public static class SeedData
{
    public const string DemoPassword = "Demo@123";
    public const string FamilyDemoEmail = "family.dubai@rahatcare.demo";
    /// <summary>CR-044: every demo account uses this domain (so hosted Production can refuse a database that holds them).</summary>
    public const string DemoEmailDomain = "@rahatcare.demo";

    /// <summary>
    /// CR-044 review: the exact accounts the demo seed creates. Hosted Production refuses a database holding any of them
    /// (a marker of demo data that a visitor can't fake: sign-up refuses demo-domain emails outside demo mode).
    /// </summary>
    public static readonly string[] DemoEmails =
    [
        "admin@rahatcare.demo", "elder@rahatcare.demo", "caregiver@rahatcare.demo", "physio@rahatcare.demo",
        "elder.dubai@rahatcare.demo", "caregiver.dubai@rahatcare.demo", FamilyDemoEmail,
    ];

    /// <summary>An address in the demo domain (any case / surrounding spaces).</summary>
    public static bool IsDemoEmail(string? email) =>
        (email ?? "").Trim().EndsWith(DemoEmailDomain, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Demo users only. The service catalogue is always present: it is inserted by the LaunchCatalogue migration.
    /// The demo admin is created only when Demo:AdminPassword is configured (never a well-known password).
    /// </summary>
    public static void Seed(AppDbContext db, string? adminPassword, ILogger logger)
    {
        if (db.Users.Any())
        {
            // CR-019: demo databases created before the family demo existed get it too (once).
            if (!db.Users.Any(u => u.Email == FamilyDemoEmail))
                SeedFamily(db, BCrypt.Net.BCrypt.HashPassword(DemoPassword));
            return;
        }

        var hash = BCrypt.Net.BCrypt.HashPassword(DemoPassword);
        const string allSkills = "Bathing,Nursing,HelpingHand";
        if (string.IsNullOrWhiteSpace(adminPassword))
            logger.LogWarning("Demo mode is on but Demo:AdminPassword is not set, so no demo admin account was created.");
        else
            db.Users.Add(new User { FullName = "Platform Admin", Email = "admin@rahatcare.demo", Phone = "+919000000001",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword), Role = UserRole.Admin, Country = Country.India });
        db.Users.AddRange(
            // India (Pune)
            new User { FullName = "Kamala Devi", Email = "elder@rahatcare.demo", Phone = "+919000000002", PasswordHash = hash, Role = UserRole.Elder, Country = Country.India,
                AddressLine = "12 MG Road", Locality = "Camp", City = "Pune", Pincode = "411001",
                // CR-038: structured emergency contact, confirmed by the elder (made-up demo data)
                EmergencyContactName = "Ravi", EmergencyContactRelation = EmergencyRelation.Son, EmergencyContactPhone = "+919000000099",
                EmergencyContactConsentAt = DateTime.UtcNow, EmergencyContactConsentVersion = ConsentTexts.Version,
                CheckInEnabled = true, CheckInEnabledAt = DateTime.UtcNow }, // CR-027
            new User { FullName = "Anita Nurse", Email = "caregiver@rahatcare.demo", Phone = "+919000000003", PasswordHash = hash, Role = UserRole.Caregiver, Country = Country.India,
                Skills = allSkills, Bio = "Registered nurse, 8 years of elder care experience in Pune.", IsVerified = true,
                Gender = CaregiverGender.Female }, // CR-032
            // CR-033: a physiotherapist, so the demo shows that only physio-skilled caregivers get physiotherapy jobs.
            new User { FullName = "Rahul Deshpande", Email = "physio@rahatcare.demo", Phone = "+919000000004", PasswordHash = hash, Role = UserRole.Caregiver,
                Country = Country.India, Skills = nameof(ServiceCategory.Physiotherapy), IsVerified = true, Gender = CaregiverGender.Male,
                Bio = "Physiotherapist (BPT), 5 years of home rehabilitation for elders in Pune." },
            // UAE (Dubai)
            new User { FullName = "Mariam Ahmed", Email = "elder.dubai@rahatcare.demo", Phone = "+971500000002", PasswordHash = hash, Role = UserRole.Elder, Country = Country.UAE,
                AddressLine = "Villa 14, Street 7", Locality = "Al Barsha 2", City = "Dubai",
                EmergencyContactName = "Omar", EmergencyContactRelation = EmergencyRelation.Son, EmergencyContactPhone = "+971500000099",
                EmergencyContactConsentAt = DateTime.UtcNow, EmergencyContactConsentVersion = ConsentTexts.Version },
            new User { FullName = "Joseph Thomas", Email = "caregiver.dubai@rahatcare.demo", Phone = "+971500000003", PasswordHash = hash, Role = UserRole.Caregiver, Country = Country.UAE,
                Skills = allSkills, Bio = "DHA-licensed nurse, 6 years of home care experience in Dubai.", IsVerified = true,
                Gender = CaregiverGender.Male } // CR-032
        );
        db.SaveChanges();
        // CR-038: the demo elders ticked the consent box themselves.
        foreach (var e in db.Users.Where(u => u.Role == UserRole.Elder && u.EmergencyContactConsentAt != null && u.EmergencyContactConsentByUserId == null))
            e.EmergencyContactConsentByUserId = e.Id;
        // CR-029: a sample Medical ID (made-up demo data).
        var kamala = db.Users.Single(u => u.Email == "elder@rahatcare.demo");
        db.MedicalInfos.Add(new MedicalInfo { ElderId = kamala.Id, BloodGroup = BloodGroup.BPositive, Allergies = "Penicillin",
            Conditions = "Type 2 diabetes, high blood pressure", Medicines = "Metformin 500 mg — morning and night\nAmlodipine 5 mg — morning",
            DoctorName = "Dr. Mehta", DoctorPhone = "+919000000088", InsuranceProvider = "Demo Health Insurance", InsurancePolicyNumber = "DEMO-12345",
            UpdatedAt = DateTime.UtcNow });
        db.SaveChanges();
        AddDemoMedicines(db, kamala.Id, ("Metformin", "1 tablet 500 mg", "08:00,20:00", WithFood.AfterFood), ("Amlodipine", "1 tablet 5 mg", "08:00", WithFood.Any));
        SeedFamily(db, hash);
    }

    /// <summary>
    /// CR-019: a family member in Dubai who manages their mother in Pune, with the India care plan already active
    /// (as if the admin had received the payment offline).
    /// </summary>
    private static void SeedFamily(AppDbContext db, string hash)
    {
        var family = new User { FullName = "Omar Sheikh", Email = FamilyDemoEmail, Phone = "+971500000004", PasswordHash = hash,
            Role = UserRole.Family, Country = Country.UAE };
        db.Users.Add(family);
        db.SaveChanges();
        var mother = new User { FullName = "Shabana Sheikh", Email = "", PasswordHash = "", Phone = "+919000000005", Role = UserRole.Elder,
            Country = Country.India, ManagedByUserId = family.Id, AddressLine = "Flat 3B, Rose Apartments", Locality = "Kothrud",
            City = "Pune", Pincode = "411038",
            CareNotes = "Uses a walking stick. Diabetic - please check sugar before walks.", CheckInEnabled = true, CheckInEnabledAt = DateTime.UtcNow }; // CR-027
        EmergencyContactRules.DefaultToFamily(mother, family, DateTime.UtcNow); // CR-038: the family member is the contact
        db.Users.Add(mother);
        db.SaveChanges();
        db.MedicalInfos.Add(new MedicalInfo { ElderId = mother.Id, BloodGroup = BloodGroup.OPositive, Allergies = "None known", // CR-029, demo data
            Conditions = "Diabetes, knee arthritis", Medicines = "Insulin — before breakfast and dinner", DoctorName = "Dr. Kulkarni",
            DoctorPhone = "+919000000077", UpdatedAt = DateTime.UtcNow });
        db.SaveChanges();
        AddDemoMedicines(db, mother.Id, ("Insulin", "10 units", "08:00,20:00", WithFood.BeforeFood));

        var plan = db.CarePlans.FirstOrDefault(p => p.IsActive && p.ElderCountry == Country.India);
        if (plan is null) return; // the plan comes from the FamilyCarePlans migration
        var now = DateTime.UtcNow;
        var (start, end) = CareCalendar.MonthOf(Country.India, now);
        db.PlanSubscriptions.Add(new PlanSubscription { FamilyUserId = family.Id, ElderId = mother.Id, CarePlanId = plan.Id,
            Status = SubscriptionStatus.Active, Price = plan.Price, Currency = plan.Currency, CreatedAt = now, ActivatedAt = now,
            CurrentPeriodStart = start, CurrentPeriodEnd = end, PaidMonths = 1, LastPaymentAt = now }); // paid for this month
        db.SaveChanges();
    }

    /// <summary>CR-030: demo medicine schedules (made-up). They count from the moment they are added.</summary>
    private static void AddDemoMedicines(AppDbContext db, int elderId, params (string Name, string Dose, string Times, WithFood Food)[] medicines)
    {
        var elder = db.Users.Single(u => u.Id == elderId);
        var today = CareCalendar.LocalDateKey(elder.Country, DateTime.UtcNow);
        foreach (var m in medicines)
            db.Medicines.Add(new Medicine { ElderId = elderId, Name = m.Name, Dose = m.Dose, Times = m.Times, WithFood = m.Food,
                StartDate = today, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
                Schedules = [new MedicineSchedule { EffectiveFrom = DateTime.UtcNow, Times = m.Times, Active = true }] });
        db.SaveChanges();
    }
}
