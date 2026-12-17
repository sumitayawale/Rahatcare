using System.Text.RegularExpressions;
using ElderCare.Api.Domain;
using ElderCare.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Api.Data;

/// <summary>
/// CR-038 data step: existing phone numbers to international form, and old free-text emergency contacts
/// ("Ravi (son) 9000000099") to the structured fields.
/// Why C# at startup and not SQL inside the migration: the rules live in one place (<see cref="PhoneRules"/>), and the
/// step also runs when production applies migrations with the release SQL script (the app runs it on its next start).
/// It is idempotent and cheap: only values that are not converted yet are looked at; anything unclear is left exactly as
/// it was (and shows in the admin's "phone numbers to fix" list). Parsed contacts get no consent (consent stays empty).
/// </summary>
public static partial class PhoneDataUpgrade
{
    public record Result(int Phones, int DoctorPhones, int Contacts);

    public static Result Run(AppDbContext db, ILogger logger)
    {
        int phones = 0, doctors = 0, contacts = 0;
        var users = db.Users.Include(u => u.ManagedBy).ToList();
        foreach (var u in users.Where(u => u.Phone.Length > 0 && !PhoneRules.IsE164(u.Phone)))
            if (TryConvert(u.Phone, u.Country, out var e164)) { u.Phone = e164; phones++; }

        var countries = users.ToDictionary(u => u.Id, u => u.Country);
        foreach (var m in db.MedicalInfos.Where(m => m.DoctorPhone != "").ToList().Where(m => !PhoneRules.IsE164(m.DoctorPhone)))
            if (countries.TryGetValue(m.ElderId, out var c) && PhoneRules.TryNormalize(m.DoctorPhone, c, out var e164, PhoneKind.Any))
            { m.DoctorPhone = e164; doctors++; }

        foreach (var e in users.Where(u => u.Role == UserRole.Elder && u.EmergencyContactPhone == "" && u.EmergencyContact.Trim() != ""))
            if (TryParseLegacyContact(e.EmergencyContact, e.Country, e.ManagedBy?.FullName, out var name, out var relation, out var phone))
            { (e.EmergencyContactName, e.EmergencyContactRelation, e.EmergencyContactPhone) = (name, relation, phone); contacts++; }

        if (phones + doctors + contacts > 0)
        {
            db.SaveChanges();
            logger.LogInformation("CR-038 phone data step: {Phones} phone(s), {Doctors} doctor phone(s), {Contacts} emergency contact(s) converted",
                phones, doctors, contacts); // counts only — never numbers or names
        }
        return new Result(phones, doctors, contacts);
    }

    /// <summary>Old numbers were typed freely: try the mobile rules first, then also landlines.</summary>
    public static bool TryConvert(string phone, Country country, out string e164) =>
        PhoneRules.TryNormalize(phone, country, out e164) || PhoneRules.TryNormalize(phone, country, out e164, PhoneKind.Any);

    [GeneratedRegex(@"^\s*(?<name>[^()0-9+]+?)\s*\((?<inside>[^)]*)\)\s*(?<rest>.*?)\s*$")]
    private static partial Regex WithBrackets();
    [GeneratedRegex(@"^\s*(?<name>[^()0-9+]+?)\s*[,:-]?\s*(?<rest>[+0-9][0-9 ()+.-]*)\s*$")]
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
