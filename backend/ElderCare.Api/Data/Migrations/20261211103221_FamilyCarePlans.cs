using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class FamilyCarePlans : Migration
    {
        // CR-019: approved by Sumit on 10 Dec 2026 — AED 499 / month for a parent in India.
        public const string PlanName = "Parents in India — Care Plan";
        public const string PlanDescription =
            "For a parent living in India, arranged by family abroad. Every calendar month: 4 nurse home visits " +
            "(vitals & medicines) and 8 companion visits (walk & chat), one-tap SOS for your parent, and a monthly " +
            "visit summary for you. Extra visits are charged at normal prices.";
        public static readonly (string Service, int VisitsPerMonth)[] PlanItems =
            [("Nurse Home Visit (vitals & medicines)", 4), ("Companion Walk & Chat", 8)];

        private static string Q(string s) => "'" + s.Replace("'", "''") + "'";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");

            migrationBuilder.AddColumn<string>(
                name: "CareNotes",
                table: "Users",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ManagedByUserId",
                table: "Users",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RaisedByUserId",
                table: "SosAlerts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BookedByUserId",
                table: "Bookings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CoveredByPlan",
                table: "Bookings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PlanSubscriptionId",
                table: "Bookings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CarePlans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    ElderCountry = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Price = table.Column<double>(type: "REAL", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarePlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CarePlanItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CarePlanId = table.Column<int>(type: "INTEGER", nullable: false),
                    ServiceOfferingId = table.Column<int>(type: "INTEGER", nullable: false),
                    VisitsPerMonth = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarePlanItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarePlanItems_CarePlans_CarePlanId",
                        column: x => x.CarePlanId,
                        principalTable: "CarePlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CarePlanItems_Services_ServiceOfferingId",
                        column: x => x.ServiceOfferingId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlanSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FamilyUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    CarePlanId = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Price = table.Column<double>(type: "REAL", nullable: false),
                    Currency = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    CurrentPeriodStart = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CurrentPeriodEnd = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PaidMonths = table.Column<int>(type: "INTEGER", nullable: false),
                    LastPaymentAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ActivatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlanSubscriptions_CarePlans_CarePlanId",
                        column: x => x.CarePlanId,
                        principalTable: "CarePlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlanSubscriptions_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlanSubscriptions_Users_FamilyUserId",
                        column: x => x.FamilyUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true,
                filter: "\"Email\" <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_Users_ManagedByUserId",
                table: "Users",
                column: "ManagedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SosAlerts_RaisedByUserId",
                table: "SosAlerts",
                column: "RaisedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_BookedByUserId",
                table: "Bookings",
                column: "BookedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_PlanSubscriptionId",
                table: "Bookings",
                column: "PlanSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_CarePlanItems_CarePlanId",
                table: "CarePlanItems",
                column: "CarePlanId");

            migrationBuilder.CreateIndex(
                name: "IX_CarePlanItems_ServiceOfferingId",
                table: "CarePlanItems",
                column: "ServiceOfferingId");

            migrationBuilder.CreateIndex(
                name: "IX_CarePlans_Name",
                table: "CarePlans",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanSubscriptions_CarePlanId",
                table: "PlanSubscriptions",
                column: "CarePlanId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanSubscriptions_ElderId_Status",
                table: "PlanSubscriptions",
                columns: new[] { "ElderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PlanSubscriptions_FamilyUserId",
                table: "PlanSubscriptions",
                column: "FamilyUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_PlanSubscriptions_PlanSubscriptionId",
                table: "Bookings",
                column: "PlanSubscriptionId",
                principalTable: "PlanSubscriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_Users_BookedByUserId",
                table: "Bookings",
                column: "BookedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SosAlerts_Users_RaisedByUserId",
                table: "SosAlerts",
                column: "RaisedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Users_ManagedByUserId",
                table: "Users",
                column: "ManagedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // CR-019: the approved care plan is catalogue data (always present, like the services).
            // CR-019 review: its services must exist (LaunchCatalogue migration); otherwise stop with a clear message
            // instead of creating a plan that silently lacks a service.
            foreach (var (service, _) in PlanItems)
                migrationBuilder.Sql(MissingServiceGuard(service));
            migrationBuilder.Sql(
                "INSERT INTO \"CarePlans\" (\"Name\", \"Description\", \"ElderCountry\", \"Price\", \"Currency\", \"IsActive\")\n" +
                $"SELECT {Q(PlanName)}, {Q(PlanDescription)}, 'India', 499, 'AED', 1\n" +
                $"WHERE NOT EXISTS (SELECT 1 FROM \"CarePlans\" WHERE \"Name\" = {Q(PlanName)});");
            foreach (var (service, visits) in PlanItems)
                migrationBuilder.Sql(
                    "INSERT INTO \"CarePlanItems\" (\"CarePlanId\", \"ServiceOfferingId\", \"VisitsPerMonth\")\n" +
                    $"SELECT p.\"Id\", s.\"Id\", {visits} FROM \"CarePlans\" p, \"Services\" s\n" +
                    $"WHERE p.\"Name\" = {Q(PlanName)} AND s.\"Name\" = {Q(service)}\n" +
                    "AND NOT EXISTS (SELECT 1 FROM \"CarePlanItems\" i WHERE i.\"CarePlanId\" = p.\"Id\" AND i.\"ServiceOfferingId\" = s.\"Id\");");
        }

        /// <summary>
        /// SQLite can only raise a custom error inside a trigger, so: a temporary table whose insert trigger aborts with
        /// the message, and one row inserted only when the service is missing. Aborting fails (and rolls back) the migration.
        /// </summary>
        public static string MissingServiceGuard(string service) =>
            "CREATE TEMP TABLE \"__PlanServiceGuard\" (\"Missing\" TEXT);\n" +
            "CREATE TEMP TRIGGER \"__PlanServiceGuardAbort\" BEFORE INSERT ON \"__PlanServiceGuard\"\n" +
            $"BEGIN SELECT RAISE(ABORT, {Q(MissingServiceMessage(service))}); END;\n" +
            $"INSERT INTO \"__PlanServiceGuard\" SELECT {Q(service)} WHERE NOT EXISTS (SELECT 1 FROM \"Services\" WHERE \"Name\" = {Q(service)});\n" +
            "DROP TRIGGER \"__PlanServiceGuardAbort\";\n" +
            "DROP TABLE \"__PlanServiceGuard\";";

        public static string MissingServiceMessage(string service) =>
            $"Care plan setup failed: the service \"{service}\" was not found in the Services table. " +
            "It is created by the LaunchCatalogue migration; restore it (same name) and run the migrations again.";

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_PlanSubscriptions_PlanSubscriptionId",
                table: "Bookings");

            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_Users_BookedByUserId",
                table: "Bookings");

            migrationBuilder.DropForeignKey(
                name: "FK_SosAlerts_Users_RaisedByUserId",
                table: "SosAlerts");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Users_ManagedByUserId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "CarePlanItems");

            migrationBuilder.DropTable(
                name: "PlanSubscriptions");

            migrationBuilder.DropTable(
                name: "CarePlans");

            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_ManagedByUserId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_SosAlerts_RaisedByUserId",
                table: "SosAlerts");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_BookedByUserId",
                table: "Bookings");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_PlanSubscriptionId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "CareNotes",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ManagedByUserId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RaisedByUserId",
                table: "SosAlerts");

            migrationBuilder.DropColumn(
                name: "BookedByUserId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "CoveredByPlan",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PlanSubscriptionId",
                table: "Bookings");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);
        }
    }
}
