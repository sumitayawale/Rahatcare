using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <summary>
    /// CR-018 (reviewer fixes 3 and 6): the approved launch catalogue is data that every environment needs, not demo data.
    /// - Empty Services table: insert Sumit's 9 approved services with INR and AED prices.
    /// - Existing services (databases created before this migration): set the approved AED price by service name,
    ///   including the names used by the earlier MVP catalogue. INR prices are left as they are.
    /// A new migration (rather than editing CountriesAndPrices) also reaches databases where that migration already ran.
    /// </summary>
    public partial class LaunchCatalogue : Migration
    {
        /// <summary>Category, Name, Description, DurationMinutes, PriceInr, PriceAed — approved by Sumit on 10 Dec 2026.</summary>
        public static readonly (string Category, string Name, string Description, int Minutes, decimal Inr, decimal Aed)[] Catalogue =
        [
            ("Bathing", "Assisted Bath", "Safe, dignified bathing support with a trained caregiver, including dressing afterwards.", 60, 599, 129),
            ("Bathing", "Bed Bath & Hygiene", "Complete hygiene care for bed-ridden elders: sponge bath, oral care and changing linen.", 45, 699, 149),
            ("Nursing", "Nurse Home Visit (vitals & medicines)", "Qualified nurse checks vitals (BP, sugar, oxygen) and reviews medicines.", 30, 799, 199),
            ("Nursing", "Wound Care & Injection", "Dressing changes, injections and post-surgery care by a registered nurse.", 45, 999, 249),
            // Non-medical attendant (meals, mobility, company; no clinical care) -> Helping Hand, not Nursing.
            ("HelpingHand", "Attendant 12-Hour Shift", "A trained attendant stays for 12 hours to help with meals, mobility, toileting and company. No medical care.", 720, 899, 450),
            ("Nursing", "12-Hour Nursing Shift", "A nurse stays for 12 hours for close monitoring and medication.", 720, 1499, 1200),
            ("HelpingHand", "Companion Walk & Chat", "A friendly companion for a walk, conversation, reading or games.", 60, 349, 59),
            ("HelpingHand", "Errands & Groceries", "Groceries, pharmacy pick-ups, bill payments and small household tasks.", 90, 399, 79),
            ("HelpingHand", "Doctor Visit Escort", "Accompany the elder to a clinic or hospital and back home.", 180, 899, 199),
        ];

        /// <summary>Names used by the MVP catalogue (before CR-018) that map to an approved service.</summary>
        private static readonly (string OldName, decimal Aed)[] LegacyNames = [("Nurse Home Visit", 199)];

        private static string Q(string s) => "'" + s.Replace("'", "''") + "'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var values = string.Join(",\n  ", Catalogue.Select(c => FormattableString.Invariant(
                $"({Q(c.Category)}, {Q(c.Name)}, {Q(c.Description)}, {c.Minutes}, {c.Inr}, {c.Aed}, 1)")));
            migrationBuilder.Sql(
                "INSERT INTO \"Services\" (\"Category\", \"Name\", \"Description\", \"DurationMinutes\", \"PriceInr\", \"PriceAed\", \"IsActive\")\n" +
                $"SELECT * FROM (VALUES\n  {values})\n" +
                "WHERE NOT EXISTS (SELECT 1 FROM \"Services\");");

            foreach (var (name, aed) in Catalogue.Select(c => (c.Name, c.Aed)).Concat(LegacyNames))
                migrationBuilder.Sql(FormattableString.Invariant($"UPDATE \"Services\" SET \"PriceAed\" = {aed} WHERE \"Name\" = {Q(name)};"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Data only: services may already be used by bookings, so they are not deleted on downgrade.
        }
    }
}
