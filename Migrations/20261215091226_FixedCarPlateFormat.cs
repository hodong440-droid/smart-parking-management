using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class FixedCarPlateFormat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Vehicles_Plate",
                table: "Vehicles");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vehicles_Plate",
                table: "Vehicles",
                sql: "DATALENGTH([Plate]) = 16 AND [Plate] COLLATE Latin1_General_100_BIN2 LIKE '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservations_Plate",
                table: "Reservations",
                sql: "DATALENGTH([Plate]) = 16 AND [Plate] COLLATE Latin1_General_100_BIN2 LIKE '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Vehicles_Plate",
                table: "Vehicles");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservations_Plate",
                table: "Reservations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vehicles_Plate",
                table: "Vehicles",
                sql: "LEN([Plate]) BETWEEN 7 AND 9 AND DATALENGTH([Plate]) = 2 * LEN([Plate]) AND [Plate] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Z0-9]%'");
        }
    }
}
