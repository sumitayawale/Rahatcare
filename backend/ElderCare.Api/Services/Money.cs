using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;

namespace ElderCare.Api.Services;

/// <summary>CR-018: launch markets and their currencies. India -> INR, UAE -> AED.</summary>
public static class Money
{
    public const string Inr = "INR";
    public const string Aed = "AED";

    public static string CurrencyFor(Country country) => country switch
    {
        Country.India => Inr,
        Country.UAE => Aed,
        _ => throw new BookingException("We don't serve this country yet", 400),
    };

    public static decimal PriceFor(ServiceOffering s, Country country) => country switch
    {
        Country.India => s.PriceInr,
        Country.UAE => s.PriceAed,
        _ => throw new BookingException("We don't serve this country yet", 400),
    };

    public static readonly string[] Currencies = [Inr, Aed];
}

/// <summary>
/// CR-019 review (Sumit, 10 Dec 2026): caregivers are paid ~75% of each visit's value, plan visits included.
/// Configured as Payouts:CaregiverSharePercent (0-100).
/// </summary>
public record PayoutSettings(int CaregiverSharePercent)
{
    public const int Default = 75;

    public static PayoutSettings From(IConfiguration config)
    {
        var percent = config.GetValue("Payouts:CaregiverSharePercent", Default);
        if (percent is < 0 or > 100) throw new InvalidOperationException("Payouts:CaregiverSharePercent must be between 0 and 100.");
        return new PayoutSettings(percent);
    }

    /// <summary>The caregiver's share of the given visit values, per currency (never added across currencies).</summary>
    public List<MoneyDto> ShareOf(IEnumerable<(string Currency, decimal Price)> visits) =>
        Money.Currencies.Select(c => new MoneyDto(
            Math.Round(visits.Where(v => v.Currency == c).Sum(v => v.Price) * CaregiverSharePercent / 100m, 2), c)).ToList();
}
