using ElderCare.Api.Data.Migrations;

namespace ElderCare.Api.Data;

/// <summary>
/// CR-043: the catalogue data (services and the approved care plan) for a new PostgreSQL database — the same rows the
/// SQLite migrations add step by step (LaunchCatalogue, FamilyCarePlans, ChoiceAndServices). Idempotent: rows are added
/// only when a row with the same name is missing. PostgreSQL needs TRUE for booleans (SQLite used 1).
/// </summary>
public static class CatalogueSeedSql
{
    private static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    public static IEnumerable<string> Postgres()
    {
        foreach (var c in LaunchCatalogue.Catalogue.Concat(CatalogueAdditions.Services))
            yield return "INSERT INTO \"Services\" (\"Category\", \"Name\", \"Description\", \"DurationMinutes\", \"PriceInr\", \"PriceAed\", \"IsActive\")\n" +
                         FormattableString.Invariant($"SELECT {Q(c.Category)}, {Q(c.Name)}, {Q(c.Description)}, {c.Minutes}, {c.Inr}, {c.Aed}, TRUE\n") +
                         $"WHERE NOT EXISTS (SELECT 1 FROM \"Services\" WHERE \"Name\" = {Q(c.Name)});";
        yield return "INSERT INTO \"CarePlans\" (\"Name\", \"Description\", \"ElderCountry\", \"Price\", \"Currency\", \"IsActive\")\n" +
                     $"SELECT {Q(FamilyCarePlans.PlanName)}, {Q(FamilyCarePlans.PlanDescription)}, 'India', 499, 'AED', TRUE\n" +
                     $"WHERE NOT EXISTS (SELECT 1 FROM \"CarePlans\" WHERE \"Name\" = {Q(FamilyCarePlans.PlanName)});";
        foreach (var (service, visits) in FamilyCarePlans.PlanItems)
            yield return "INSERT INTO \"CarePlanItems\" (\"CarePlanId\", \"ServiceOfferingId\", \"VisitsPerMonth\")\n" +
                         $"SELECT p.\"Id\", s.\"Id\", {visits} FROM \"CarePlans\" p, \"Services\" s\n" +
                         $"WHERE p.\"Name\" = {Q(FamilyCarePlans.PlanName)} AND s.\"Name\" = {Q(service)}\n" +
                         "AND NOT EXISTS (SELECT 1 FROM \"CarePlanItems\" i WHERE i.\"CarePlanId\" = p.\"Id\" AND i.\"ServiceOfferingId\" = s.\"Id\");";
    }
}
