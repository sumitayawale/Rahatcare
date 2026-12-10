using ElderCare.Api.Domain;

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
