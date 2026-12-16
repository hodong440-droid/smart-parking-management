using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class PersistentVehicles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "VehicleId", table: "ParkingSessions", type: "bigint", nullable: true);

            migrationBuilder.CreateTable(
                name: "Vehicles",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Plate = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.Id);
                    table.UniqueConstraint("AK_Vehicles_Id_Plate", x => new { x.Id, x.Plate });
                    table.CheckConstraint("CK_Vehicles_Plate", "LEN([Plate]) BETWEEN 7 AND 9 AND DATALENGTH([Plate]) = 2 * LEN([Plate]) AND [Plate] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^A-Z0-9]%'");
                });

            // One identity per normalized plate, even when several old tickets share it.
            migrationBuilder.Sql("""
                INSERT INTO Vehicles (Plate)
                SELECT LicensePlateNormalized FROM ParkingSessions
                GROUP BY LicensePlateNormalized ORDER BY MIN(Id);

                UPDATE s SET VehicleId = v.Id
                FROM ParkingSessions s JOIN Vehicles v ON v.Plate = s.LicensePlateNormalized;
                """);

            migrationBuilder.AlterColumn<long>(
                name: "VehicleId", table: "ParkingSessions", type: "bigint", nullable: false,
                oldClrType: typeof(long), oldType: "bigint", oldNullable: true);

            migrationBuilder.DropColumn(name: "LicensePlateRaw", table: "ParkingSessions");

            migrationBuilder.CreateIndex(
                name: "IX_ParkingSessions_VehicleId_LicensePlateNormalized",
                table: "ParkingSessions",
                columns: new[] { "VehicleId", "LicensePlateNormalized" });

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Plate",
                table: "Vehicles",
                column: "Plate",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ParkingSessions_Vehicles_VehicleId_LicensePlateNormalized",
                table: "ParkingSessions",
                columns: new[] { "VehicleId", "LicensePlateNormalized" },
                principalTable: "Vehicles",
                principalColumns: new[] { "Id", "Plate" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ParkingSessions_Vehicles_VehicleId_LicensePlateNormalized",
                table: "ParkingSessions");

            migrationBuilder.DropTable(
                name: "Vehicles");

            migrationBuilder.DropIndex(
                name: "IX_ParkingSessions_VehicleId_LicensePlateNormalized",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "VehicleId",
                table: "ParkingSessions");

            migrationBuilder.AddColumn<string>(
                name: "LicensePlateRaw",
                table: "ParkingSessions",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql("UPDATE ParkingSessions SET LicensePlateRaw = LicensePlateNormalized;");
        }
    }
}
