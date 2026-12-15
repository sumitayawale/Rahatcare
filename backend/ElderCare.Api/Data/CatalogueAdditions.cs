namespace ElderCare.Api.Data;

/// <summary>
/// CR-033 (Sumit's decisions 1 and 2, 14 Dec 2026): services added after the launch catalogue. Inserted by the
/// ChoiceAndServices migration if a service with the same name doesn't exist yet. The care plan is unchanged.
/// </summary>
public static class CatalogueAdditions
{
    public static readonly (string Category, string Name, string Description, int Minutes, decimal Inr, decimal Aed)[] Services =
    [
        ("Physiotherapy", "Physiotherapy Session at Home",
            "A qualified physiotherapist comes to your home for gentle exercises that ease pain, keep you moving and help prevent falls.",
            45, 799, 249),
        ("HelpingHand", "Home-Cooked Meals (cook visits, 2 hours)",
            "A cook comes to your home and prepares the day's fresh meals the way you like them, then tidies the kitchen.",
            120, 499, 119),
    ];

    private static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    public static IEnumerable<string> InsertSql() => Services.Select(c =>
        "INSERT INTO \"Services\" (\"Category\", \"Name\", \"Description\", \"DurationMinutes\", \"PriceInr\", \"PriceAed\", \"IsActive\")\n" +
        FormattableString.Invariant($"SELECT {Q(c.Category)}, {Q(c.Name)}, {Q(c.Description)}, {c.Minutes}, {c.Inr}, {c.Aed}, 1\n") +
        $"WHERE NOT EXISTS (SELECT 1 FROM \"Services\" WHERE \"Name\" = {Q(c.Name)});");
}
