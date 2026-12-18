using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ElderCare.Api.Data.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <summary>
        /// CR-043 review: the catalogue data this migration adds, frozen as literals (11 services, the approved care plan
        /// and its 2 items — the same rows the SQLite migrations add). A migration must never change once released, so
        /// it does not read the live catalogue code; later catalogue changes need a new migration (a test checks that
        /// these literals still match the catalogue, so drift is noticed).
        /// </summary>
        public static readonly string[] SeedSql =
        [
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'Bathing', 'Assisted Bath', 'Safe, dignified bathing support with a trained caregiver, including dressing afterwards.', 60, 599, 129, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Assisted Bath');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'Bathing', 'Bed Bath & Hygiene', 'Complete hygiene care for bed-ridden elders: sponge bath, oral care and changing linen.', 45, 699, 149, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Bed Bath & Hygiene');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'Nursing', 'Nurse Home Visit (vitals & medicines)', 'Qualified nurse checks vitals (BP, sugar, oxygen) and reviews medicines.', 30, 799, 199, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Nurse Home Visit (vitals & medicines)');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'Nursing', 'Wound Care & Injection', 'Dressing changes, injections and post-surgery care by a registered nurse.', 45, 999, 249, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Wound Care & Injection');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'HelpingHand', 'Attendant 12-Hour Shift', 'A trained attendant stays for 12 hours to help with meals, mobility, toileting and company. No medical care.', 720, 899, 450, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Attendant 12-Hour Shift');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'Nursing', '12-Hour Nursing Shift', 'A nurse stays for 12 hours for close monitoring and medication.', 720, 1499, 1200, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = '12-Hour Nursing Shift');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'HelpingHand', 'Companion Walk & Chat', 'A friendly companion for a walk, conversation, reading or games.', 60, 349, 59, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Companion Walk & Chat');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'HelpingHand', 'Errands & Groceries', 'Groceries, pharmacy pick-ups, bill payments and small household tasks.', 90, 399, 79, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Errands & Groceries');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'HelpingHand', 'Doctor Visit Escort', 'Accompany the elder to a clinic or hospital and back home.', 180, 899, 199, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Doctor Visit Escort');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'Physiotherapy', 'Physiotherapy Session at Home', 'A qualified physiotherapist comes to your home for gentle exercises that ease pain, keep you moving and help prevent falls.', 45, 799, 249, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Physiotherapy Session at Home');
            """,
            """
            INSERT INTO "Services" ("Category", "Name", "Description", "DurationMinutes", "PriceInr", "PriceAed", "IsActive")
            SELECT 'HelpingHand', 'Home-Cooked Meals (cook visits, 2 hours)', 'A cook comes to your home and prepares the day''s fresh meals the way you like them, then tidies the kitchen.', 120, 499, 119, TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "Name" = 'Home-Cooked Meals (cook visits, 2 hours)');
            """,
            """
            INSERT INTO "CarePlans" ("Name", "Description", "ElderCountry", "Price", "Currency", "IsActive")
            SELECT 'Parents in India — Care Plan', 'For a parent living in India, arranged by family abroad. Every calendar month: 4 nurse home visits (vitals & medicines) and 8 companion visits (walk & chat), one-tap SOS for your parent, and a monthly visit summary for you. Extra visits are charged at normal prices.', 'India', 499, 'AED', TRUE
            WHERE NOT EXISTS (SELECT 1 FROM "CarePlans" WHERE "Name" = 'Parents in India — Care Plan');
            """,
            """
            INSERT INTO "CarePlanItems" ("CarePlanId", "ServiceOfferingId", "VisitsPerMonth")
            SELECT p."Id", s."Id", 4 FROM "CarePlans" p, "Services" s
            WHERE p."Name" = 'Parents in India — Care Plan' AND s."Name" = 'Nurse Home Visit (vitals & medicines)'
            AND NOT EXISTS (SELECT 1 FROM "CarePlanItems" i WHERE i."CarePlanId" = p."Id" AND i."ServiceOfferingId" = s."Id");
            """,
            """
            INSERT INTO "CarePlanItems" ("CarePlanId", "ServiceOfferingId", "VisitsPerMonth")
            SELECT p."Id", s."Id", 8 FROM "CarePlans" p, "Services" s
            WHERE p."Name" = 'Parents in India — Care Plan' AND s."Name" = 'Companion Walk & Chat'
            AND NOT EXISTS (SELECT 1 FROM "CarePlanItems" i WHERE i."CarePlanId" = p."Id" AND i."ServiceOfferingId" = s."Id");
            """
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CarePlans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    ElderCountry = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Price = table.Column<double>(type: "double precision", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarePlans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Services",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Category = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                    PriceInr = table.Column<double>(type: "double precision", nullable: false),
                    PriceAed = table.Column<double>(type: "double precision", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Services", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FullName = table.Column<string>(type: "text", nullable: false),
                    Email = table.Column<string>(type: "text", nullable: false),
                    Phone = table.Column<string>(type: "text", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    Country = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "India"),
                    AddressLine = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Locality = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Pincode = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    EmergencyContact = table.Column<string>(type: "text", nullable: false),
                    EmergencyContactName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EmergencyContactRelation = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    EmergencyContactPhone = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EmergencyContactConsentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EmergencyContactConsentByUserId = table.Column<int>(type: "integer", nullable: true),
                    EmergencyContactConsentVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    MessagesConsentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MessagesConsentVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Skills = table.Column<string>(type: "text", nullable: false),
                    Bio = table.Column<string>(type: "text", nullable: false),
                    IsVerified = table.Column<bool>(type: "boolean", nullable: false),
                    Gender = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    PrefersWomenCaregivers = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SecurityStamp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ManagedByUserId = table.Column<int>(type: "integer", nullable: true),
                    CareNotes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CheckInEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CheckInDeadlineMinutes = table.Column<int>(type: "integer", nullable: false),
                    CheckInEnabledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Users_Users_ManagedByUserId",
                        column: x => x.ManagedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CarePlanItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CarePlanId = table.Column<int>(type: "integer", nullable: false),
                    ServiceOfferingId = table.Column<int>(type: "integer", nullable: false),
                    VisitsPerMonth = table.Column<int>(type: "integer", nullable: false)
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
                name: "CallbackRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequestedByUserId = table.Column<int>(type: "integer", nullable: false),
                    ElderId = table.Column<int>(type: "integer", nullable: true),
                    Reason = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DoneAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DoneByUserId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CallbackRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CallbackRequests_Users_DoneByUserId",
                        column: x => x.DoneByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CallbackRequests_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CallbackRequests_Users_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CheckIns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    LocalDate = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ConfirmedByUserId = table.Column<int>(type: "integer", nullable: false),
                    ConfirmedByRole = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckIns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CheckIns_Users_ConfirmedByUserId",
                        column: x => x.ConfirmedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckIns_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FavouriteCaregivers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    CaregiverId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FavouriteCaregivers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FavouriteCaregivers_Users_CaregiverId",
                        column: x => x.CaregiverId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FavouriteCaregivers_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MedicalInfos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    BloodGroup = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Allergies = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Conditions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Medicines = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    DoctorName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DoctorPhone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    InsuranceProvider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    InsurancePolicyNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MedicalInfos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicalInfos_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Medicines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Dose = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Times = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    WithFood = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    StartDate = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    EndDate = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Medicines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Medicines_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlanSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FamilyUserId = table.Column<int>(type: "integer", nullable: false),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    CarePlanId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Price = table.Column<double>(type: "double precision", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    CurrentPeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CurrentPeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PaidMonths = table.Column<int>(type: "integer", nullable: false),
                    LastPaymentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActivatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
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

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TokenHash = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RotatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReplacedById = table.Column<int>(type: "integer", nullable: true),
                    SecurityStamp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SosAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    RaisedByUserId = table.Column<int>(type: "integer", nullable: true),
                    Message = table.Column<string>(type: "text", nullable: false),
                    Resolved = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SosAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SosAlerts_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SosAlerts_Users_RaisedByUserId",
                        column: x => x.RaisedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicineDoses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MedicineId = table.Column<int>(type: "integer", nullable: false),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    LocalDate = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Time = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    TakenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    MarkedByUserId = table.Column<int>(type: "integer", nullable: false),
                    MarkedByRole = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MedicineDoses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicineDoses_Medicines_MedicineId",
                        column: x => x.MedicineId,
                        principalTable: "Medicines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MedicineDoses_Users_MarkedByUserId",
                        column: x => x.MarkedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MedicineSchedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MedicineId = table.Column<int>(type: "integer", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Times = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MedicineSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MedicineSchedules_Medicines_MedicineId",
                        column: x => x.MedicineId,
                        principalTable: "Medicines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Bookings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    ServiceOfferingId = table.Column<int>(type: "integer", nullable: false),
                    CaregiverId = table.Column<int>(type: "integer", nullable: true),
                    CancelledCaregiverName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ScheduledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Country = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "India"),
                    Price = table.Column<double>(type: "double precision", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "INR"),
                    AddressLine = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Locality = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    City = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Pincode = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    Review = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    BookedByUserId = table.Column<int>(type: "integer", nullable: true),
                    CoveredByPlan = table.Column<bool>(type: "boolean", nullable: false),
                    PlanSubscriptionId = table.Column<int>(type: "integer", nullable: true),
                    WomenOnly = table.Column<bool>(type: "boolean", nullable: false),
                    PreferredCaregiverId = table.Column<int>(type: "integer", nullable: true),
                    PreferredHoldUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ArrivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    HasArrivalPhoto = table.Column<bool>(type: "boolean", nullable: false),
                    ArrivalLatitude = table.Column<double>(type: "double precision", nullable: true),
                    ArrivalLongitude = table.Column<double>(type: "double precision", nullable: true),
                    ArrivalAccuracyMeters = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bookings_PlanSubscriptions_PlanSubscriptionId",
                        column: x => x.PlanSubscriptionId,
                        principalTable: "PlanSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Services_ServiceOfferingId",
                        column: x => x.ServiceOfferingId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_BookedByUserId",
                        column: x => x.BookedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_CaregiverId",
                        column: x => x.CaregiverId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_PreferredCaregiverId",
                        column: x => x.PreferredCaregiverId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MissedCheckInResolutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ElderId = table.Column<int>(type: "integer", nullable: false),
                    LocalDate = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ByUserId = table.Column<int>(type: "integer", nullable: false),
                    SosAlertId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissedCheckInResolutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MissedCheckInResolutions_SosAlerts_SosAlertId",
                        column: x => x.SosAlertId,
                        principalTable: "SosAlerts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MissedCheckInResolutions_Users_ByUserId",
                        column: x => x.ByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MissedCheckInResolutions_Users_ElderId",
                        column: x => x.ElderId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArrivalPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BookingId = table.Column<int>(type: "integer", nullable: false),
                    CaregiverId = table.Column<int>(type: "integer", nullable: false),
                    ContentType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Data = table.Column<byte[]>(type: "bytea", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArrivalPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArrivalPhotos_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArrivalPhotos_BookingId",
                table: "ArrivalPhotos",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArrivalPhotos_CreatedAt",
                table: "ArrivalPhotos",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_BookedByUserId",
                table: "Bookings",
                column: "BookedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_CaregiverId",
                table: "Bookings",
                column: "CaregiverId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ElderId",
                table: "Bookings",
                column: "ElderId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_PlanSubscriptionId",
                table: "Bookings",
                column: "PlanSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_PreferredCaregiverId",
                table: "Bookings",
                column: "PreferredCaregiverId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ServiceOfferingId",
                table: "Bookings",
                column: "ServiceOfferingId");

            migrationBuilder.CreateIndex(
                name: "IX_CallbackRequests_DoneByUserId",
                table: "CallbackRequests",
                column: "DoneByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CallbackRequests_ElderId",
                table: "CallbackRequests",
                column: "ElderId");

            migrationBuilder.CreateIndex(
                name: "IX_CallbackRequests_RequestedByUserId",
                table: "CallbackRequests",
                column: "RequestedByUserId",
                unique: true,
                filter: "\"DoneAt\" IS NULL");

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
                name: "IX_CheckIns_ConfirmedByUserId",
                table: "CheckIns",
                column: "ConfirmedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_ElderId_LocalDate",
                table: "CheckIns",
                columns: new[] { "ElderId", "LocalDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FavouriteCaregivers_CaregiverId",
                table: "FavouriteCaregivers",
                column: "CaregiverId");

            migrationBuilder.CreateIndex(
                name: "IX_FavouriteCaregivers_ElderId_CaregiverId",
                table: "FavouriteCaregivers",
                columns: new[] { "ElderId", "CaregiverId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MedicalInfos_ElderId",
                table: "MedicalInfos",
                column: "ElderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MedicineDoses_ElderId_LocalDate",
                table: "MedicineDoses",
                columns: new[] { "ElderId", "LocalDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicineDoses_MarkedByUserId",
                table: "MedicineDoses",
                column: "MarkedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicineDoses_MedicineId_LocalDate_Time",
                table: "MedicineDoses",
                columns: new[] { "MedicineId", "LocalDate", "Time" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_ElderId",
                table: "Medicines",
                column: "ElderId");

            migrationBuilder.CreateIndex(
                name: "IX_MedicineSchedules_MedicineId_EffectiveFrom",
                table: "MedicineSchedules",
                columns: new[] { "MedicineId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_MissedCheckInResolutions_ByUserId",
                table: "MissedCheckInResolutions",
                column: "ByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MissedCheckInResolutions_ElderId_LocalDate",
                table: "MissedCheckInResolutions",
                columns: new[] { "ElderId", "LocalDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MissedCheckInResolutions_SosAlertId",
                table: "MissedCheckInResolutions",
                column: "SosAlertId");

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

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SosAlerts_ElderId",
                table: "SosAlerts",
                column: "ElderId");

            migrationBuilder.CreateIndex(
                name: "IX_SosAlerts_RaisedByUserId",
                table: "SosAlerts",
                column: "RaisedByUserId");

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

            // CR-043: catalogue data (services, the approved care plan), as the SQLite migrations add it — frozen above.
            foreach (var sql in SeedSql) migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArrivalPhotos");

            migrationBuilder.DropTable(
                name: "CallbackRequests");

            migrationBuilder.DropTable(
                name: "CarePlanItems");

            migrationBuilder.DropTable(
                name: "CheckIns");

            migrationBuilder.DropTable(
                name: "FavouriteCaregivers");

            migrationBuilder.DropTable(
                name: "MedicalInfos");

            migrationBuilder.DropTable(
                name: "MedicineDoses");

            migrationBuilder.DropTable(
                name: "MedicineSchedules");

            migrationBuilder.DropTable(
                name: "MissedCheckInResolutions");

            migrationBuilder.DropTable(
                name: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "Bookings");

            migrationBuilder.DropTable(
                name: "Medicines");

            migrationBuilder.DropTable(
                name: "SosAlerts");

            migrationBuilder.DropTable(
                name: "PlanSubscriptions");

            migrationBuilder.DropTable(
                name: "Services");

            migrationBuilder.DropTable(
                name: "CarePlans");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
