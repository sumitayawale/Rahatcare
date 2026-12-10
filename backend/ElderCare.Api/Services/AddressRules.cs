using ElderCare.Api.Domain;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-013: structured address. AddressLine (house / flat / street) is private; Locality + City is the coarse "area"
/// that caregivers may see before accepting a job.
/// CR-018: India needs a 6-digit PIN code. The UAE has no postal codes (Locality is the "Area / community" and City the
/// city / emirate), so a PIN code is not required there and is not stored.
/// </summary>
public static class AddressRules
{
    public const int LineMax = 200;
    public const int PartMax = 80;
    public const string PincodePattern = @"^\s*\d{6}\s*$";
    public const string PincodeMessage = "PIN code must be 6 digits";

    public record Parts(string AddressLine, string Locality, string City, string Pincode);

    public static bool IsEmpty(string? line, string? locality, string? city, string? pincode) =>
        new[] { line, locality, city, pincode }.All(string.IsNullOrWhiteSpace);

    /// <summary>For a booking: the address counts as "given" if any part except the PIN code is filled in.</summary>
    public static bool IsEmpty(string? line, string? locality, string? city) =>
        new[] { line, locality, city }.All(string.IsNullOrWhiteSpace);

    /// <summary>Trims and checks all four parts. Throws a 400 BookingException with a plain-language message.</summary>
    public static Parts Normalize(Country country, string? line, string? locality, string? city, string? pincode)
    {
        var isIndia = country == Country.India;
        var p = new Parts(line?.Trim() ?? "", locality?.Trim() ?? "", city?.Trim() ?? "", isIndia ? pincode?.Trim() ?? "" : "");
        if (p.AddressLine.Length == 0) throw new BookingException("Please enter the house / flat / street");
        if (p.Locality.Length == 0) throw new BookingException(isIndia ? "Please enter the area / locality" : "Please enter the area / community");
        if (p.City.Length == 0) throw new BookingException(isIndia ? "Please enter the city" : "Please enter the city / emirate");
        if (isIndia && !System.Text.RegularExpressions.Regex.IsMatch(p.Pincode, PincodePattern)) throw new BookingException(PincodeMessage);
        if (p.AddressLine.Length > LineMax || p.Locality.Length > PartMax || p.City.Length > PartMax)
            throw new BookingException("Address is too long");
        return p;
    }

    /// <summary>Full address for people allowed to see it, e.g. "12 MG Road, Camp, Pune 411001".</summary>
    public static string Format(string line, string locality, string city, string pincode)
    {
        var cityPin = string.Join(' ', new[] { city, pincode }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return string.Join(", ", new[] { line, locality, cityPin }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>Coarse area for open jobs: "Locality, City" from the structured fields only.</summary>
    public static string Area(string locality, string city) =>
        string.Join(", ", new[] { locality, city }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
}

/// <summary>CR-018: simple phone check for India and UAE: optional +91 / +971, then 7-12 digits (spaces/dashes allowed).</summary>
public static class PhoneRules
{
    public const string Pattern = @"^\s*(\+(91|971)[\s-]?)?\d(?:[\s-]?\d){6,11}\s*$";
    public const string Message = "Please enter a phone number, e.g. 98765 43210, +91 98765 43210 or +971 50 123 4567";
}
