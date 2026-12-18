using System.Globalization;
using System.Text;
using ElderCare.Api.Domain;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-038: one place for phone numbers. What the person typed + their country → international E.164 form
/// ("+919000000002"), so numbers can be dialled (and, later, messaged) reliably. Hand-written rules (Sumit's decision 1,
/// no library):
/// - Spaces, dashes, dots and brackets are ignored; "00" at the start means "+".
/// - India: a 10-digit mobile starting 6–9, optionally after 0, 91 or +91 → +91XXXXXXXXXX.
///   <see cref="PhoneKind.Any"/> (a doctor's number) also allows 10-digit landlines starting 1–5 (e.g. 020 2553 1234).
/// - UAE: a mobile 5XXXXXXXX (or 05…, 971…, +971…) → +9715XXXXXXXX. <see cref="PhoneKind.Any"/> (a doctor's number)
///   also allows landlines 2/3/4/6/7/9 + 7 digits → +971…
/// - Any other number typed WITH "+" and its country code (families abroad: UK, US…): 8–15 digits, first digit 1–9.
/// </summary>
public static class PhoneRules
{
    public const int MaxInputLength = 30;
    public const string IndiaMessage = "Please enter a mobile number like 98765 43210, or with a country code like +44 7700 900123";
    public const string UaeMessage = "Please enter a mobile number like 050 123 4567, or with a country code like +44 7700 900123";
    public const string AnyIndiaMessage = "Please enter a phone number like 98765 43210 or 020 2553 1234, or with a country code like +44 20 7946 0958";
    public const string AnyUaeMessage = "Please enter a phone number like 050 123 4567 or 04 123 4567, or with a country code like +44 20 7946 0958";

    public static string MessageFor(Country country, PhoneKind kind = PhoneKind.Mobile) => (country, kind) switch
    {
        (Country.UAE, PhoneKind.Mobile) => UaeMessage,
        (Country.UAE, _) => AnyUaeMessage,
        (_, PhoneKind.Mobile) => IndiaMessage,
        _ => AnyIndiaMessage,
    };

    /// <summary>Normalises, or throws a 400 <see cref="BookingException"/> with a plain-language message.</summary>
    public static string Normalize(string? input, Country country, PhoneKind kind = PhoneKind.Mobile) =>
        TryNormalize(input, country, out var e164, kind) ? e164 : throw new BookingException(MessageFor(country, kind));

    public static bool TryNormalize(string? input, Country country, out string e164, PhoneKind kind = PhoneKind.Mobile)
    {
        e164 = "";
        if (string.IsNullOrWhiteSpace(input)) return false;
        var trimmed = input.Trim();
        if (trimmed.Length > MaxInputLength) return false; // the limit applies to what is left after trimming
        var sb = new StringBuilder();
        foreach (var ch in trimmed)
        {
            if (char.IsAsciiDigit(ch)) sb.Append(ch);
            else if (ch == '+' && sb.Length == 0) sb.Append(ch);
            else if (ch is '-' or '.' or '(' or ')' or '\t' || IsInvisibleOrSpace(ch)) continue;
            else return false; // letters, a "+" in the middle, anything else
        }
        var s = sb.ToString();
        if (s.StartsWith("00")) s = "+" + s[2..];
        if (s.StartsWith('+'))
        {
            var digits = s[1..];
            if (digits.Length == 0 || digits.Contains('+')) return false;
            // Our two markets keep their own exact rules, also when typed with the country code.
            if (digits.StartsWith("91")) return India(TrimTrunkZero(digits[2..]), kind, out e164);
            if (digits.StartsWith("971")) return Uae(TrimTrunkZero(digits[3..]), kind, out e164);
            if (digits.Length is < 8 or > 15 || digits[0] == '0') return false;
            e164 = s;
            return true;
        }
        return country == Country.UAE
            ? (s.StartsWith("971") && s.Length > 9 ? Uae(TrimTrunkZero(s[3..]), kind, out e164) : Uae(TrimTrunkZero(s), kind, out e164))
            : (s.StartsWith("91") && s.Length == 12 ? India(s[2..], kind, out e164) : India(TrimTrunkZero(s), kind, out e164));
    }

    /// <summary>True for a value that is already in our E.164 form (used to list "phone numbers to fix").</summary>
    public static bool IsE164(string? phone) =>
        !string.IsNullOrEmpty(phone) && phone[0] == '+' && phone.Length is >= 9 and <= 16 && phone[1] != '0' && phone[1..].All(char.IsAsciiDigit);

    /// <summary>Readable form: "+91 90000 00002", "+971 50 000 0002", "+971 4 123 4567"; other countries "+44 7700900123".</summary>
    public static string Format(string? e164)
    {
        if (!IsE164(e164)) return e164 ?? "";
        var d = e164![1..];
        if (d.StartsWith("91") && d.Length == 12) return $"+91 {d[2..7]} {d[7..]}";
        if (d.StartsWith("9715") && d.Length == 12) return $"+971 {d[3..5]} {d[5..8]} {d[8..]}";
        if (d.StartsWith("971") && d.Length == 11) return $"+971 {d[3]} {d[4..7]} {d[7..]}";
        return e164;
    }

    /// <summary>Spaces of any kind and invisible format characters (e.g. from copy-paste): ignored.</summary>
    private static bool IsInvisibleOrSpace(char ch) =>
        CharUnicodeInfo.GetUnicodeCategory(ch) is UnicodeCategory.SpaceSeparator or UnicodeCategory.Format;

    private static string TrimTrunkZero(string national) => national.StartsWith('0') ? national[1..] : national;

    private static bool India(string national, PhoneKind kind, out string e164)
    {
        e164 = "";
        if (national.Length != 10 || !national.All(char.IsAsciiDigit)) return false;
        var first = national[0];
        var ok = first is >= '6' and <= '9' || (kind == PhoneKind.Any && first is >= '1' and <= '5');
        if (!ok) return false;
        e164 = "+91" + national;
        return true;
    }

    private static bool Uae(string national, PhoneKind kind, out string e164)
    {
        e164 = "";
        if (!national.All(char.IsAsciiDigit)) return false;
        var mobile = national.Length == 9 && national[0] == '5';
        var landline = kind == PhoneKind.Any && national.Length == 8 && national[0] is '2' or '3' or '4' or '6' or '7' or '9';
        if (!mobile && !landline) return false;
        e164 = "+971" + national;
        return true;
    }
}

/// <summary>Mobile: people we may message (users, emergency contacts). Any: also landlines (a doctor's clinic).</summary>
public enum PhoneKind { Mobile, Any }
