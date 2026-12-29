using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class OutdoorLotSlotTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SlotCameraId",
                table: "ParkingSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SlotConfidence",
                table: "ParkingSessions",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SlotObservedUtc",
                table: "ParkingSessions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotSource",
                table: "ParkingSessions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AiSlotMonitoringEnabled",
                table: "ParkingLots",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OutdoorSingleLevel",
                table: "ParkingLots",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "SlotCameraRois",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParkingLotId = table.Column<int>(type: "int", nullable: false),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    SlotId = table.Column<long>(type: "bigint", nullable: false),
                    X = table.Column<double>(type: "float", nullable: false),
                    Y = table.Column<double>(type: "float", nullable: false),
                    Width = table.Column<double>(type: "float", nullable: false),
                    Height = table.Column<double>(type: "float", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlotCameraRois", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SlotCameraRois_ParkingDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "ParkingDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SlotCameraRois_ParkingLots_ParkingLotId",
                        column: x => x.ParkingLotId,
                        principalTable: "ParkingLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SlotCameraRois_ParkingMapCells_SlotId",
                        column: x => x.SlotId,
                        principalTable: "ParkingMapCells",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SlotObservations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParkingLotId = table.Column<int>(type: "int", nullable: false),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    SlotId = table.Column<long>(type: "bigint", nullable: false),
                    SessionId = table.Column<long>(type: "bigint", nullable: true),
                    PlateNormalized = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Confidence = table.Column<double>(type: "float", nullable: false),
                    StableFrames = table.Column<int>(type: "int", nullable: false),
                    ObservedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlotObservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SlotObservations_ParkingDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "ParkingDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SlotObservations_ParkingLots_ParkingLotId",
                        column: x => x.ParkingLotId,
                        principalTable: "ParkingLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SlotObservations_ParkingMapCells_SlotId",
                        column: x => x.SlotId,
                        principalTable: "ParkingMapCells",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SlotObservations_ParkingSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ParkingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SlotCameraRois_DeviceId_SlotId",
                table: "SlotCameraRois",
                columns: new[] { "DeviceId", "SlotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SlotCameraRois_ParkingLotId",
                table: "SlotCameraRois",
                column: "ParkingLotId");

            migrationBuilder.CreateIndex(
                name: "IX_SlotCameraRois_SlotId",
                table: "SlotCameraRois",
                column: "SlotId");

            migrationBuilder.CreateIndex(
                name: "IX_SlotObservations_DeviceId",
                table: "SlotObservations",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_SlotObservations_EventId",
                table: "SlotObservations",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SlotObservations_ParkingLotId_Status_ObservedUtc",
                table: "SlotObservations",
                columns: new[] { "ParkingLotId", "Status", "ObservedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SlotObservations_SessionId",
                table: "SlotObservations",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_SlotObservations_SlotId",
                table: "SlotObservations",
                column: "SlotId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SlotCameraRois");

            migrationBuilder.DropTable(
                name: "SlotObservations");

            migrationBuilder.DropColumn(
                name: "SlotCameraId",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "SlotConfidence",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "SlotObservedUtc",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "SlotSource",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "AiSlotMonitoringEnabled",
                table: "ParkingLots");

            migrationBuilder.DropColumn(
                name: "OutdoorSingleLevel",
                table: "ParkingLots");
        }
    }
}
