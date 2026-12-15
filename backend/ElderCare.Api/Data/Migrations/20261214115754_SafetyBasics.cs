using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SafetyBasics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CheckInDeadlineMinutes",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "CheckInEnabled",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckInEnabledAt",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CallbackRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RequestedByUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DoneAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DoneByUserId = table.Column<int>(type: "INTEGER", nullable: true)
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    LocalDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    ConfirmedByUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    ConfirmedByRole = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                name: "MedicalInfos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    BloodGroup = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                    Allergies = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Conditions = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Medicines = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    DoctorName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    DoctorPhone = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    InsuranceProvider = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    InsurancePolicyNumber = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                name: "MissedCheckInResolutions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    LocalDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ByUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    SosAlertId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                name: "IX_CheckIns_ConfirmedByUserId",
                table: "CheckIns",
                column: "ConfirmedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_ElderId_LocalDate",
                table: "CheckIns",
                columns: new[] { "ElderId", "LocalDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MedicalInfos_ElderId",
                table: "MedicalInfos",
                column: "ElderId",
                unique: true);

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CallbackRequests");

            migrationBuilder.DropTable(
                name: "CheckIns");

            migrationBuilder.DropTable(
                name: "MedicalInfos");

            migrationBuilder.DropTable(
                name: "MissedCheckInResolutions");

            migrationBuilder.DropColumn(
                name: "CheckInDeadlineMinutes",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CheckInEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CheckInEnabledAt",
                table: "Users");
        }
    }
}
