using System.Text.RegularExpressions;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Data;

/// <summary>
/// CR-038 data step: existing phone numbers to international form, and old free-text emergency contacts
/// ("Ravi (son) 9000000099") to the structured fields.
/// Why C# at startup and not SQL inside the migration: the rules live in one place (<see cref="PhoneRules"/>), and the
/// step also runs when production applies migrations with the release script (the app runs it on its next start).
/// - Only rows that still need work are read, and only the columns needed (never password hashes or health data): a
///   phone that isn't "+digits" yet, an elder with old contact text but no structured contact, a doctor's phone that
///   isn't "+digits". Values that can't be read stay as they are (listed in the admin's "phone numbers to fix"), so they
///   are looked at again on each start — normally none.
/// - Each update is guarded by the old value (UPDATE … WHERE Id = x AND Phone = old), so it is idempotent and safe if
///   two instances start at once.
/// - It never blocks startup: any error is logged (counts and the error type only — never numbers or names) and ignored.
/// Parsed contacts get no consent (consent stays empty).
/// </summary>
public static partial class PhoneDataUpgrade
{
    public record Result(int Phones, int DoctorPhones, int Contacts);

    /// <summary>Old free-text contacts longer than this are not parsed (left for a person to fix).</summary>
    public const int MaxLegacyContactLength = 200;

    public static Result Run(AppDbContext db, ILogger logger)
    {
        try
        {
            var r = new Result(ConvertUserPhones(db), ConvertDoctorPhones(db), ConvertLegacyContacts(db));
            if (r.Phones + r.DoctorPhones + r.Contacts > 0)
                logger.LogInformation("CR-038 phone data step: {Phones} phone(s), {Doctors} doctor phone(s), {Contacts} emergency contact(s) converted",
                    r.Phones, r.DoctorPhones, r.Contacts); // counts only — never numbers or names
            return r;
        }
        catch (Exception ex)
        {
            logger.LogWarning("CR-038 phone data step skipped this time ({Error}); the app starts normally", ex.GetType().Name);
            return new Result(0, 0, 0);
        }
    }

    // A value "needs work" unless it is "+digits": SQL finds the candidates, C# makes the exact E.164 check.
    private static int ConvertUserPhones(AppDbContext db)
    {
        var rows = db.Users.AsNoTracking()
            .Where(u => u.Phone != "" && (!u.Phone.StartsWith("+") || u.Phone.Contains(" ") || u.Phone.Contains("-") || u.Phone.Contains("(") || u.Phone.Contains(".")))
            .Select(u => new { u.Id, u.Phone, u.Country }).ToList();
        var n = 0;
        foreach (var r in rows.Where(r => !PhoneRules.IsE164(r.Phone)))
            if (TryConvert(r.Phone, r.Country, out var e164))
                n += db.Users.Where(u => u.Id == r.Id && u.Phone == r.Phone).ExecuteUpdate(s => s.SetProperty(u => u.Phone, e164));
        return n;
    }

    private static int ConvertDoctorPhones(AppDbContext db)
    {
        var rows = (from m in db.MedicalInfos.AsNoTracking()
                    where m.DoctorPhone != "" && (!m.DoctorPhone.StartsWith("+") || m.DoctorPhone.Contains(" ") || m.DoctorPhone.Contains("-")
                                                  || m.DoctorPhone.Contains("(") || m.DoctorPhone.Contains("."))
                    join u in db.Users.AsNoTracking() on m.ElderId equals u.Id
                    select new { m.Id, m.DoctorPhone, u.Country }).ToList();
        var n = 0;
        foreach (var r in rows.Where(r => !PhoneRules.IsE164(r.DoctorPhone)))
            if (PhoneRules.TryNormalize(r.DoctorPhone, r.Country, out var e164, PhoneKind.Any))
                n += db.MedicalInfos.Where(m => m.Id == r.Id && m.DoctorPhone == r.DoctorPhone).ExecuteUpdate(s => s.SetProperty(m => m.DoctorPhone, e164));
        return n;
    }

    private static int ConvertLegacyContacts(AppDbContext db)
    {
        var rows = db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Elder && u.EmergencyContactPhone == "" && u.EmergencyContact != "")
            .Select(u => new { u.Id, u.EmergencyContact, u.Country, FamilyName = u.ManagedBy != null ? u.ManagedBy.FullName : null }).ToList();
        var n = 0;
        foreach (var r in rows)
            if (TryParseLegacyContact(r.EmergencyContact, r.Country, r.FamilyName, out var name, out var relation, out var phone))
                n += db.Users.Where(u => u.Id == r.Id && u.EmergencyContactPhone == "" && u.EmergencyContact == r.EmergencyContact)
                    .ExecuteUpdate(s => s.SetProperty(u => u.EmergencyContactName, name)
                        .SetProperty(u => u.EmergencyContactRelation, (EmergencyRelation?)relation)
                        .SetProperty(u => u.EmergencyContactPhone, phone));
        return n;
    }

    /// <summary>Old numbers were typed freely: try the mobile rules first, then also landlines.</summary>
    public static bool TryConvert(string phone, Country country, out string e164) =>
        PhoneRules.TryNormalize(phone, country, out e164) || PhoneRules.TryNormalize(phone, country, out e164, PhoneKind.Any);

    // Guarded twice against slow patterns on odd text: the length cap below and a 100 ms match timeout.
    [GeneratedRegex(@"^\s*(?<name>[^()0-9+]+?)\s*\((?<inside>[^)]*)\)\s*(?<rest>.*?)\s*$", RegexOptions.None, 100)]
    private static partial Regex WithBrackets();
    [GeneratedRegex(@"^\s*(?<name>[^()0-9+]+?)\s*[,:-]?\s*(?<rest>[+0-9][0-9 ()+.-]*)\s*$", RegexOptions.None, 100)]
    private static partial Regex NameThenNumber();

    /// <summary>
    /// "Ravi (son) 9000000099", "Omar Sheikh (+971 50 000 0004)" (the old family default) or "Ravi 9000000099".
    /// The relationship word becomes the enum (son, daughter, wife/husband, brother/sister, friend, neighbour; else Other);
    /// the managing family member's own name becomes "Family".
    /// </summary>
    public static bool TryParseLegacyContact(string text, Country country, string? familyName,
        out string name, out EmergencyRelation relation, out string phone)
    {
        (name, relation, phone) = ("", EmergencyRelation.Other, "");
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLegacyContactLength) return false;
        try { return Parse(text, country, familyName, out name, out relation, out phone); }
        catch (RegexMatchTimeoutException) { (name, relation, phone) = ("", EmergencyRelation.Other, ""); return false; }
    }

    private static bool Parse(string text, Country country, string? familyName, out string name, out EmergencyRelation relation, out string phone)
    {
        (name, relation, phone) = ("", EmergencyRelation.Other, "");
        string rawPhone, word = "";
        if (WithBrackets().Match(text) is { Success: true } m)
        {
            name = m.Groups["name"].Value.Trim();
            var inside = m.Groups["inside"].Value.Trim();
            var rest = m.Groups["rest"].Value.Trim();
            if (rest.Length == 0 && inside.Any(char.IsAsciiDigit)) rawPhone = inside; // "Name (phone)"
            else { rawPhone = rest; word = inside; }
        }
        else if (NameThenNumber().Match(text) is { Success: true } n) { name = n.Groups["name"].Value.Trim(); rawPhone = n.Groups["rest"].Value; }
        else return false;

        if (name.Length is < 2 or > 100 || !TryConvert(rawPhone, country, out phone)) { (name, phone) = ("", ""); return false; }
        relation = familyName is not null && string.Equals(name, familyName.Trim(), StringComparison.OrdinalIgnoreCase)
            ? EmergencyRelation.Family : RelationFromWord(word);
        return true;
    }

    public static EmergencyRelation RelationFromWord(string word) => word.Trim().ToLowerInvariant() switch
    {
        "son" => EmergencyRelation.Son,
        "daughter" => EmergencyRelation.Daughter,
        "wife" or "husband" or "spouse" => EmergencyRelation.Spouse,
        "brother" or "sister" or "sibling" => EmergencyRelation.Sibling,
        "friend" => EmergencyRelation.Friend,
        "neighbour" or "neighbor" => EmergencyRelation.Neighbour,
        "family" => EmergencyRelation.Family,
        _ => EmergencyRelation.Other,
    };
}
