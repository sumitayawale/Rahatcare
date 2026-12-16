using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CareTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "ArrivalAccuracyMeters",
                table: "Bookings",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ArrivalLatitude",
                table: "Bookings",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ArrivalLongitude",
                table: "Bookings",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArrivedAt",
                table: "Bookings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasArrivalPhoto",
                table: "Bookings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ArrivalPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BookingId = table.Column<int>(type: "INTEGER", nullable: false),
                    CaregiverId = table.Column<int>(type: "INTEGER", nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Data = table.Column<byte[]>(type: "BLOB", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "Medicines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Dose = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Times = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    WithFood = table.Column<string>(type: "TEXT", maxLength: 12, nullable: false),
                    StartDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    EndDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Active = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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
                name: "MedicineDoses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MedicineId = table.Column<int>(type: "INTEGER", nullable: false),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    LocalDate = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Time = table.Column<string>(type: "TEXT", maxLength: 5, nullable: false),
                    TakenAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    MarkedByUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    MarkedByRole = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false)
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MedicineId = table.Column<int>(type: "INTEGER", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Times = table.Column<string>(type: "TEXT", maxLength: 36, nullable: false),
                    Active = table.Column<bool>(type: "INTEGER", nullable: false)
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArrivalPhotos");

            migrationBuilder.DropTable(
                name: "MedicineDoses");

            migrationBuilder.DropTable(
                name: "MedicineSchedules");

            migrationBuilder.DropTable(
                name: "Medicines");

            migrationBuilder.DropColumn(
                name: "ArrivalAccuracyMeters",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "ArrivalLatitude",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "ArrivalLongitude",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "ArrivedAt",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "HasArrivalPhoto",
                table: "Bookings");
        }
    }
}
