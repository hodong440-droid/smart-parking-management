using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class AddFloorToCadMap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ParkingMapCells_ParkingLotId_Row_Col",
                table: "ParkingMapCells");

            migrationBuilder.AddColumn<int>(
                name: "Floor",
                table: "ParkingMapCells",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ParkingMapCells_ParkingLotId_Floor_Row_Col",
                table: "ParkingMapCells",
                columns: new[] { "ParkingLotId", "Floor", "Row", "Col" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ParkingMapCells_ParkingLotId_Floor_Row_Col",
                table: "ParkingMapCells");

            migrationBuilder.DropColumn(
                name: "Floor",
                table: "ParkingMapCells");

            migrationBuilder.CreateIndex(
                name: "IX_ParkingMapCells_ParkingLotId_Row_Col",
                table: "ParkingMapCells",
                columns: new[] { "ParkingLotId", "Row", "Col" },
                unique: true);
        }
    }
}
