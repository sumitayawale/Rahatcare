using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChoiceAndServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "Users",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "PreferNotToSay"); // CR-032: existing caregivers (and other users) start as "Prefer not to say"

            migrationBuilder.AddColumn<bool>(
                name: "PrefersWomenCaregivers",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PreferredCaregiverId",
                table: "Bookings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PreferredHoldUntil",
                table: "Bookings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WomenOnly",
                table: "Bookings",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FavouriteCaregivers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ElderId = table.Column<int>(type: "INTEGER", nullable: false),
                    CaregiverId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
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

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_PreferredCaregiverId",
                table: "Bookings",
                column: "PreferredCaregiverId");

            migrationBuilder.CreateIndex(
                name: "IX_FavouriteCaregivers_CaregiverId",
                table: "FavouriteCaregivers",
                column: "CaregiverId");

            migrationBuilder.CreateIndex(
                name: "IX_FavouriteCaregivers_ElderId_CaregiverId",
                table: "FavouriteCaregivers",
                columns: new[] { "ElderId", "CaregiverId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_Users_PreferredCaregiverId",
                table: "Bookings",
                column: "PreferredCaregiverId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // CR-033: two new approved services (data, like LaunchCatalogue): inserted if not there yet (by name).
            foreach (var sql in Data.CatalogueAdditions.InsertSql()) migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_Users_PreferredCaregiverId",
                table: "Bookings");

            migrationBuilder.DropTable(
                name: "FavouriteCaregivers");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_PreferredCaregiverId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PrefersWomenCaregivers",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PreferredCaregiverId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "PreferredHoldUntil",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "WomenOnly",
                table: "Bookings");
        }
    }
}
