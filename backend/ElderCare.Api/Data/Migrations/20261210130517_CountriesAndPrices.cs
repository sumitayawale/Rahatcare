using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElderCare.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CountriesAndPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Price",
                table: "Services",
                newName: "PriceInr");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Users",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "India");

            migrationBuilder.AddColumn<double>(
                name: "PriceAed",
                table: "Services",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Bookings",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "India");

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Bookings",
                type: "TEXT",
                maxLength: 3,
                nullable: false,
                defaultValue: "INR");

            migrationBuilder.AddColumn<double>(
                name: "Price",
                table: "Bookings",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            // CR-018: existing bookings (all in India before this change) get their price snapshot from the service.
            migrationBuilder.Sql(
                "UPDATE \"Bookings\" SET \"Price\" = (SELECT \"PriceInr\" FROM \"Services\" WHERE \"Services\".\"Id\" = \"Bookings\".\"ServiceOfferingId\");");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Country",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PriceAed",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "Bookings");

            migrationBuilder.RenameColumn(
                name: "PriceInr",
                table: "Services",
                newName: "Price");
        }
    }
}
