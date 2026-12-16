using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class AddServicePackagesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ServicePackageId",
                table: "ParkingLots",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ServicePackages",
                columns: table => new
                {
                    PackageId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PackageName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DurationDays = table.Column<int>(type: "int", nullable: false),
                    MaxParkingLots = table.Column<int>(type: "int", nullable: true),
                    MaxSlotsPerLot = table.Column<int>(type: "int", nullable: true),
                    MaxLanes = table.Column<int>(type: "int", nullable: true),
                    MaxStaff = table.Column<int>(type: "int", nullable: true),
                    AllowAutoBarrier = table.Column<bool>(type: "bit", nullable: false),
                    AllowSlotSensor = table.Column<bool>(type: "bit", nullable: false),
                    AllowExportReport = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServicePackages", x => x.PackageId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParkingLots_ServicePackageId",
                table: "ParkingLots",
                column: "ServicePackageId");

            migrationBuilder.AddForeignKey(
                name: "FK_ParkingLots_ServicePackages_ServicePackageId",
                table: "ParkingLots",
                column: "ServicePackageId",
                principalTable: "ServicePackages",
                principalColumn: "PackageId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ParkingLots_ServicePackages_ServicePackageId",
                table: "ParkingLots");

            migrationBuilder.DropTable(
                name: "ServicePackages");

            migrationBuilder.DropIndex(
                name: "IX_ParkingLots_ServicePackageId",
                table: "ParkingLots");

            migrationBuilder.DropColumn(
                name: "ServicePackageId",
                table: "ParkingLots");
        }
    }
}
