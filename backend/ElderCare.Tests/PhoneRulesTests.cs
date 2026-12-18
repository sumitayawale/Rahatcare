using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ElderCare.Tests;

/// <summary>CR-038: phone numbers in international (E.164) form — the hand-written rules for India, the UAE and "+" numbers.</summary>
public class PhoneRulesTests
{
    [Theory]
    // India mobiles: plain, spaces, dashes, dots, brackets, 0 / 91 / +91 / 0091 prefixes, "+91 (0)…"
    [InlineData("India", "9876543210", "+919876543210")]
    [InlineData("India", "98765 43210", "+919876543210")]
    [InlineData("India", "98765-43210", "+919876543210")]
    [InlineData("India", "(98765) 43.210", "+919876543210")]
    [InlineData("India", "09876543210", "+919876543210")]
    [InlineData("India", "919876543210", "+919876543210")]
    [InlineData("India", "+91 98765 43210", "+919876543210")]
    [InlineData("India", "+91-98765-43210", "+919876543210")]
    [InlineData("India", "0091 98765 43210", "+919876543210")]
    [InlineData("India", "+91 (0) 98765 43210", "+919876543210")]
    [InlineData("India", "6000000000", "+916000000000")]
    // UAE mobiles: 50 / 050 / 971 / +971 / 00971; landlines
    [InlineData("UAE", "501234567", "+971501234567")]
    [InlineData("UAE", "050 123 4567", "+971501234567")]
    [InlineData("UAE", "050-123-4567", "+971501234567")]
    [InlineData("UAE", "971501234567", "+971501234567")]
    [InlineData("UAE", "+971 50 123 4567", "+971501234567")]
    [InlineData("UAE", "00971 50 123 4567", "+971501234567")]
    [InlineData("UAE", "+971 050 123 4567", "+971501234567")]
    // pasted with invisible characters: no-break and thin spaces, zero-width space, a tab, a direction mark
    [InlineData("India", "98765\u00a043210", "+919876543210")]
    [InlineData("India", "\u200b98765\u2009432\t10\u200e", "+919876543210")]
    [InlineData("UAE", "050\u202f123\u20604567", "+971501234567")]
    [InlineData("India", "   98765 43210                       ", "+919876543210")] // long only because of outer spaces
    // Other countries, typed with "+": accepted whatever the user's country (families abroad)
    [InlineData("India", "+44 7700 900123", "+447700900123")]
    [InlineData("UAE", "+1 (415) 555-0100", "+14155550100")]
    [InlineData("India", "0044 7700 900123", "+447700900123")]
    [InlineData("UAE", "+91 98765 43210", "+919876543210")] // an Indian number for a UAE user
    [InlineData("India", "+971 50 123 4567", "+971501234567")] // a UAE number for an Indian user
    public void Valid_NumbersBecomeE164(string country, string input, string expected)
    {
        Assert.True(PhoneRules.TryNormalize(input, Enum.Parse<Country>(country), out var e164));
        Assert.Equal(expected, e164);
        Assert.True(PhoneRules.IsE164(e164));
    }

    [Theory]
    [InlineData("India", "")]
    [InlineData("India", "   ")]
    [InlineData("India", "call me")]
    [InlineData("India", "98765O4321")]          // letter O
    [InlineData("India", "987654321")]           // 9 digits
    [InlineData("India", "98765432101")]         // 11 digits
    [InlineData("India", "5876543210")]          // mobiles start 6–9
    [InlineData("India", "2025531234")]          // a landline is not a mobile
    [InlineData("India", "+91 98765 4321")]      // +91 with 9 digits
    [InlineData("India", "+91 91 98765 43210")]  // double country code
    [InlineData("India", "91 91 98765 43210")]
    [InlineData("India", "050 123 4567")]        // a UAE local number for an Indian account
    [InlineData("India", "98765+43210")]         // "+" in the middle
    [InlineData("UAE", "9876543210")]            // an Indian local number for a UAE account
    [InlineData("UAE", "50123456")]              // UAE mobile too short
    [InlineData("UAE", "5012345678")]            // too long
    [InlineData("UAE", "+971 50 123 456")]
    [InlineData("UAE", "+971 1 123 4567")]       // no such UAE area code
    [InlineData("UAE", "04 123 4567")]           // a UAE landline is not a mobile (doctor's numbers only)
    [InlineData("UAE", "+971 2 123 4567")]
    [InlineData("India", "+1234567")]            // too short (7 digits)
    [InlineData("India", "+1234567890123456")]   // too long (16 digits)
    [InlineData("India", "+0 123 456 789")]      // country codes don't start with 0
    [InlineData("India", "+")]
    [InlineData("India", "+44 7700 900123 ext 5")]
    [InlineData("India", "1234567890123456789012345678901")] // over the length limit
    public void Invalid_NumbersAreRefused(string country, string input)
    {
        Assert.False(PhoneRules.TryNormalize(input, Enum.Parse<Country>(country), out _));
        var ex = Assert.Throws<BookingException>(() => PhoneRules.Normalize(input, Enum.Parse<Country>(country)));
        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("country code like +44", ex.Message);
    }

    [Theory]
    [InlineData("India", "020 2553 1234", "+912025531234")] // Pune landline (doctor's clinic)
    [InlineData("India", "1123456789", "+911123456789")]     // Delhi landline
    [InlineData("India", "98765 43210", "+919876543210")]
    [InlineData("UAE", "04 123 4567", "+97141234567")]
    [InlineData("UAE", "+971 2 123 4567", "+97121234567")]
    [InlineData("UAE", "050 123 4567", "+971501234567")]
    public void AnyKind_AlsoAllowsLandlines(string country, string input, string expected)
    {
        Assert.True(PhoneRules.TryNormalize(input, Enum.Parse<Country>(country), out var e164, PhoneKind.Any));
        Assert.Equal(expected, e164);
    }

    [Theory]
    [InlineData("+919000000002", "+91 90000 00002")]
    [InlineData("+971500000002", "+971 50 000 0002")]
    [InlineData("+97141234567", "+971 4 123 4567")]
    [InlineData("+447700900123", "+447700900123")]
    [InlineData("9000000002", "9000000002")] // not E.164: shown as stored
    public void Format_IsReadable(string stored, string shown) => Assert.Equal(shown, PhoneRules.Format(stored));

    [Fact]
    public void Messages_AreCountryAware()
    {
        Assert.Contains("98765 43210", PhoneRules.MessageFor(Country.India));
        Assert.Contains("050 123 4567", PhoneRules.MessageFor(Country.UAE));
    }
}

/// <summary>CR-038: the structured emergency contact and its consent record.</summary>
public class EmergencyContactRulesTests
{
    private static User Elder() => new() { Id = 7, FullName = "Kamala", Role = UserRole.Elder, Country = Country.India };
    private static readonly DateTime T0 = new(2026, 12, 17, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Apply_StoresE164_AndConsentWithVersion()
    {
        var e = Elder();
        EmergencyContactRules.Apply(e, new EmergencyContactRequest(" Ravi ", EmergencyRelation.Son, "90000 00099", true), 7, T0);
        Assert.Equal(("Ravi", EmergencyRelation.Son, "+919000000099", T0, 7, ConsentTexts.Version),
            (e.EmergencyContactName, e.EmergencyContactRelation, e.EmergencyContactPhone, e.EmergencyContactConsentAt, e.EmergencyContactConsentByUserId, e.EmergencyContactConsentVersion));
        Assert.Equal("Ravi (son) +91 90000 00099", EmergencyContactRules.Display(e));
        Assert.Equal("Elder", EmergencyContactRules.ToDto(e)!.ConsentBy);
    }

    [Fact]
    public void SameContactTickedAgain_KeepsTheOriginalConsent_ChangedPhoneWithoutTick_ClearsIt()
    {
        var e = Elder();
        EmergencyContactRules.Apply(e, new EmergencyContactRequest("Ravi", EmergencyRelation.Son, "9000000099", true), 7, T0);
        EmergencyContactRules.Apply(e, new EmergencyContactRequest("Ravi", EmergencyRelation.Son, "+91 90000 00099", true), 7, T0.AddDays(1));
        Assert.Equal(T0, e.EmergencyContactConsentAt); // unchanged contact: the original record stays

        EmergencyContactRules.Apply(e, new EmergencyContactRequest("Ravi", EmergencyRelation.Son, "9000000088", false), 7, T0.AddDays(2));
        Assert.Equal("+919000000088", e.EmergencyContactPhone);
        Assert.Null(e.EmergencyContactConsentAt); // changed and not re-ticked: not confirmed
        Assert.Null(e.EmergencyContactConsentByUserId);
        Assert.Null(e.EmergencyContactConsentVersion);

        EmergencyContactRules.Apply(e, new EmergencyContactRequest("Ravi", EmergencyRelation.Son, "9000000088", true), 99, T0.AddDays(3));
        Assert.Equal((T0.AddDays(3), 99), (e.EmergencyContactConsentAt, e.EmergencyContactConsentByUserId));
        Assert.Equal("Family", EmergencyContactRules.ToDto(e)!.ConsentBy);
    }

    [Theory]
    [InlineData(null, "Son", "9000000099", true, "Please add an emergency contact")]
    [InlineData("Ravi", null, "9000000099", true, "Please add an emergency contact")]
    [InlineData("Ravi", "Son", "", true, "Please add an emergency contact")]
    [InlineData("R", "Son", "9000000099", true, "2 to 100 letters")]
    [InlineData("Ravi", "Son", "12345", true, "Emergency contact's phone: Please enter a mobile number")]
    [InlineData("Ravi", "Son", "9000000099", false, "Please tick the box")]
    public void Apply_RefusesIncompleteContacts_WithPlainMessages(string? name, string? relation, string phone, bool consent, string message)
    {
        var req = new EmergencyContactRequest(name, relation is null ? null : Enum.Parse<EmergencyRelation>(relation), phone, consent);
        var ex = Assert.Throws<BookingException>(() => EmergencyContactRules.Apply(Elder(), req, 7, T0, requireConsent: true));
        Assert.Contains(message, ex.Message);
    }

    [Fact]
    public void LegacyTextOnly_IsStillShown()
    {
        var e = Elder();
        e.EmergencyContact = "Neighbour Mrs Rao";
        Assert.Equal("Neighbour Mrs Rao", EmergencyContactRules.Display(e));
        Assert.Null(EmergencyContactRules.ToDto(e));
    }
}

/// <summary>CR-038: the data step converts old numbers by country and reads old free-text contacts; unclear values stay.</summary>
public class PhoneDataUpgradeTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;

    public PhoneDataUpgradeTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate();
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private User Add(string name, UserRole role, Country country, string phone, string emergency = "", int? managedBy = null)
    {
        var u = new User { FullName = name, Email = managedBy is null ? $"{Guid.NewGuid():N}@x.com" : "", Role = role, Country = country,
            Phone = phone, EmergencyContact = emergency, ManagedByUserId = managedBy };
        _db.Users.Add(u);
        _db.SaveChanges();
        return u;
    }

    [Fact]
    public void OldNumbers_ConvertedByCountry_UnclearOnesKept_ContactsParsed_AndRunningAgainChangesNothing()
    {
        var india = Add("Kamala", UserRole.Elder, Country.India, "9000000002", "Ravi (son) 9000000099");
        var uae = Add("Mariam", UserRole.Elder, Country.UAE, "+971 50 000 0002", "Omar (son) +971 50 000 0099");
        var family = Add("Omar Sheikh", UserRole.Family, Country.UAE, "050 000 0004");
        var managed = Add("Shabana", UserRole.Elder, Country.India, "09000000005", "Omar Sheikh (+971 50 000 0004)", family.Id);
        var noBrackets = Add("Lata", UserRole.Elder, Country.India, "+91 98765 43210", "Sunil 98765 00000");
        var landline = Add("Clinic user", UserRole.Caregiver, Country.India, "020 2553 1234");
        var unclear = Add("Old", UserRole.Caregiver, Country.India, "1");
        var unclearContact = Add("Rao", UserRole.Elder, Country.India, "9876543210", "ask the neighbour");
        _db.MedicalInfos.Add(new MedicalInfo { ElderId = india.Id, DoctorPhone = "020-2553-1234" });
        _db.MedicalInfos.Add(new MedicalInfo { ElderId = uae.Id, DoctorPhone = "Dr's mobile" });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        var r = PhoneDataUpgrade.Run(_db, NullLogger.Instance);
        _db.ChangeTracker.Clear();
        var users = _db.Users.AsNoTracking().ToDictionary(u => u.Id);

        Assert.Equal("+919000000002", users[india.Id].Phone);
        Assert.Equal("+971500000002", users[uae.Id].Phone);
        Assert.Equal("+971500000004", users[family.Id].Phone);
        Assert.Equal("+919000000005", users[managed.Id].Phone);
        Assert.Equal("+919876543210", users[noBrackets.Id].Phone);
        Assert.Equal("+912025531234", users[landline.Id].Phone); // old data: landlines are converted too
        Assert.Equal("1", users[unclear.Id].Phone);              // kept as it was (listed for the admin)

        Assert.Equal(("Ravi", EmergencyRelation.Son, "+919000000099"), Contact(users[india.Id]));
        Assert.Equal(("Omar", EmergencyRelation.Son, "+971500000099"), Contact(users[uae.Id]));
        Assert.Equal(("Omar Sheikh", EmergencyRelation.Family, "+971500000004"), Contact(users[managed.Id]));
        Assert.Equal(("Sunil", EmergencyRelation.Other, "+919876500000"), Contact(users[noBrackets.Id]));
        Assert.Equal(("", (EmergencyRelation?)null, ""), Contact(users[unclearContact.Id]));
        Assert.Equal("ask the neighbour", users[unclearContact.Id].EmergencyContact); // the old text is never removed
        Assert.All(users.Values, u => Assert.Null(u.EmergencyContactConsentAt));   // parsed contacts have no consent

        var doctors = _db.MedicalInfos.AsNoTracking().ToDictionary(m => m.ElderId, m => m.DoctorPhone);
        Assert.Equal("+912025531234", doctors[india.Id]);
        Assert.Equal("Dr's mobile", doctors[uae.Id]);
        Assert.Equal(new PhoneDataUpgrade.Result(7, 1, 4), r);

        Assert.Equal(new PhoneDataUpgrade.Result(0, 0, 0), PhoneDataUpgrade.Run(_db, NullLogger.Instance)); // idempotent
    }

    private static (string, EmergencyRelation?, string) Contact(User u) => (u.EmergencyContactName, u.EmergencyContactRelation, u.EmergencyContactPhone);

    [Fact]
    public void HostileLegacyText_IsSkippedQuickly_AndLeftForAPerson()
    {
        var hostile = new string(' ', 4999) + "x"; // made catastrophic backtracking possible before the review fix
        var odd = Add("Odd", UserRole.Elder, Country.India, "+919876543210", hostile);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = PhoneDataUpgrade.Run(_db, NullLogger.Instance);
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 1000, $"took {sw.ElapsedMilliseconds} ms");
        Assert.Equal(new PhoneDataUpgrade.Result(0, 0, 0), r);
        var u = _db.Users.AsNoTracking().Single(x => x.Id == odd.Id);
        Assert.Equal(hostile, u.EmergencyContact); // untouched
        Assert.Equal("", u.EmergencyContactPhone);  // so it shows in the admin's "phone numbers to fix"
        // a near-limit (200) adversarial text is also quick: the regex has a match timeout as well
        sw.Restart();
        Assert.False(PhoneDataUpgrade.TryParseLegacyContact(new string(' ', 199) + "x", Country.India, null, out _, out _, out _));
        Assert.True(sw.ElapsedMilliseconds < 1000);
    }

    [Theory]
    [InlineData("Ravi (wife) 9000000099", EmergencyRelation.Spouse)]
    [InlineData("Ravi (Brother) 9000000099", EmergencyRelation.Sibling)]
    [InlineData("Ravi (neighbor) 9000000099", EmergencyRelation.Neighbour)]
    [InlineData("Ravi (cousin) 9000000099", EmergencyRelation.Other)]
    public void RelationshipWords(string text, EmergencyRelation expected)
    {
        Assert.True(PhoneDataUpgrade.TryParseLegacyContact(text, Country.India, null, out var name, out var relation, out var phone));
        Assert.Equal(("Ravi", expected, "+919000000099"), (name, relation, phone));
    }
}

/// <summary>CR-038 review: the data step reads only what it needs and does nothing on a clean database.</summary>
public class PhoneDataUpgradeQueryTests : IDisposable
{
    private sealed class Recorder : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];
        public bool On { get; set; }
        private void Note(DbCommand c) { if (On) Commands.Add(c.CommandText); }
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand c, CommandEventData e, InterceptionResult<DbDataReader> r) { Note(c); return r; }
        public override InterceptionResult<int> NonQueryExecuting(DbCommand c, CommandEventData e, InterceptionResult<int> r) { Note(c); return r; }
    }

    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly Recorder _rec = new();
    private readonly AppDbContext _db;

    public PhoneDataUpgradeQueryTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).AddInterceptors(_rec).Options);
        _db.Database.Migrate();
        SeedData.Seed(_db, "Admin@12345", NullLogger.Instance); // demo data: already in the new form
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    [Fact]
    public void CleanDatabase_TouchesNoRows_AndNeverReadsPasswordsOrHealthData()
    {
        _rec.On = true;
        Assert.Equal(new PhoneDataUpgrade.Result(0, 0, 0), PhoneDataUpgrade.Run(_db, NullLogger.Instance));
        Assert.DoesNotContain(_rec.Commands, c => c.Contains("UPDATE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(_rec.Commands, c => c.Contains("PasswordHash") || c.Contains("Allergies") || c.Contains("CareNotes"));
    }

    [Fact]
    public void AnError_NeverBlocksStartup()
    {
        _db.Dispose(); // a broken context: the step logs and returns
        Assert.Equal(new PhoneDataUpgrade.Result(0, 0, 0), PhoneDataUpgrade.Run(_db, NullLogger.Instance));
    }
}
