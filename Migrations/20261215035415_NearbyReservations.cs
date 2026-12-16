using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class NearbyReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Retain the existing lot index for history queries.
            migrationBuilder.AddColumn<bool>(
                name: "NeedsReview",
                table: "ParkingSessions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "SlotId",
                table: "ParkingSessions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Ticket",
                table: "ParkingSessions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValueSql: "NEWID()");

            migrationBuilder.AddColumn<int>(
                name: "Capacity",
                table: "ParkingLots",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DemoLocation",
                table: "ParkingLots",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "GateLatitude",
                table: "ParkingLots",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "GateLongitude",
                table: "ParkingLots",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UsesMap",
                table: "ParkingLots",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Only known seed records get illustrative map pins. Preserve all original grid cells.
            migrationBuilder.Sql("""
                UPDATE ParkingLots SET UsesMap=0, Capacity=10, DemoLocation=1,
                    GateLatitude=18.6746, GateLongitude=105.6923
                WHERE Id=1 AND Name=N'Bãi đỗ ô tô Trung Tâm TP. Vinh' AND MapRows=7 AND MapCols=10
                    AND (SELECT COUNT(*) FROM ParkingMapCells WHERE ParkingLotId=1 AND Floor=1 AND CellType='SLOT')=10;
                UPDATE ParkingLots SET DemoLocation=1, GateLatitude=18.6681, GateLongitude=105.6805
                WHERE Id=2 AND Name=N'Bãi đỗ ô tô Vincom Vinh';
                UPDATE ParkingLots SET DemoLocation=1, GateLatitude=18.6712, GateLongitude=105.6941
                WHERE Id=3 AND Name=N'Bãi đỗ xe Hầm Ngầm Quảng Trường Vinh (Demo CAD)';
                """);

            migrationBuilder.CreateTable(
                name: "Reservations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParkingLotId = table.Column<int>(type: "int", nullable: false),
                    PhoneKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Plate = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ArrivedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DistanceMeters = table.Column<int>(type: "int", nullable: false),
                    TravelSeconds = table.Column<int>(type: "int", nullable: false),
                    IsDemo = table.Column<bool>(type: "bit", nullable: false),
                    SessionId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reservations_ParkingLots_ParkingLotId",
                        column: x => x.ParkingLotId,
                        principalTable: "ParkingLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_ParkingSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ParkingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParkingSessions_ParkingLotId_LicensePlateNormalized",
                table: "ParkingSessions",
                columns: new[] { "ParkingLotId", "LicensePlateNormalized" },
                unique: true,
                filter: "[Status] IN ('PARKING','PAID')");

            migrationBuilder.CreateIndex(
                name: "IX_ParkingSessions_SlotId",
                table: "ParkingSessions",
                column: "SlotId",
                unique: true,
                filter: "[SlotId] IS NOT NULL AND [Status] IN ('PARKING','PAID')");

            migrationBuilder.CreateIndex(
                name: "IX_ParkingSessions_Ticket",
                table: "ParkingSessions",
                column: "Ticket",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Code",
                table: "Reservations",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_ParkingLotId_Status_ExpiresUtc",
                table: "Reservations",
                columns: new[] { "ParkingLotId", "Status", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_PhoneKey",
                table: "Reservations",
                column: "PhoneKey",
                unique: true,
                filter: "[Status] IN ('HELD','ARRIVED')");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Plate",
                table: "Reservations",
                column: "Plate",
                unique: true,
                filter: "[Status] IN ('HELD','ARRIVED')");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_SessionId",
                table: "Reservations",
                column: "SessionId",
                unique: true,
                filter: "[SessionId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ParkingSessions_ParkingMapCells_SlotId",
                table: "ParkingSessions",
                column: "SlotId",
                principalTable: "ParkingMapCells",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ParkingSessions_ParkingMapCells_SlotId",
                table: "ParkingSessions");

            migrationBuilder.DropTable(
                name: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_ParkingSessions_ParkingLotId_LicensePlateNormalized",
                table: "ParkingSessions");

            migrationBuilder.DropIndex(
                name: "IX_ParkingSessions_SlotId",
                table: "ParkingSessions");

            migrationBuilder.DropIndex(
                name: "IX_ParkingSessions_Ticket",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "NeedsReview",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "SlotId",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "Ticket",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "Capacity",
                table: "ParkingLots");

            migrationBuilder.DropColumn(
                name: "DemoLocation",
                table: "ParkingLots");

            migrationBuilder.DropColumn(
                name: "GateLatitude",
                table: "ParkingLots");

            migrationBuilder.DropColumn(
                name: "GateLongitude",
                table: "ParkingLots");

            migrationBuilder.DropColumn(
                name: "UsesMap",
                table: "ParkingLots");

        }
    }
}
