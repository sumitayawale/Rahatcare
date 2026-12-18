using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhoneNumbersAndEmergencyContacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // CR-038: schema only. Converting existing numbers and old free-text contacts is done by
            // Data/PhoneDataUpgrade.cs at startup (one implementation of the rules; also runs after the release SQL script).
            migrationBuilder.AddColumn<DateTime>(
                name: "EmergencyContactConsentAt",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmergencyContactConsentByUserId",
                table: "Users",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactConsentVersion",
                table: "Users",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactName",
                table: "Users",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactPhone",
                table: "Users",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EmergencyContactRelation",
                table: "Users",
                type: "TEXT",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MessagesConsentAt",
                table: "Users",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MessagesConsentVersion",
                table: "Users",
                type: "TEXT",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmergencyContactConsentAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "EmergencyContactConsentByUserId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "EmergencyContactConsentVersion",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "EmergencyContactName",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "EmergencyContactPhone",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "EmergencyContactRelation",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MessagesConsentAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "MessagesConsentVersion",
                table: "Users");
        }
    }
}
