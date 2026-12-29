using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class GateCameraProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "GateVerifiedUtc",
                table: "ParkingLots",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GateCameras",
                columns: table => new
                {
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    GateCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Direction = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GateCameras", x => x.DeviceId);
                    table.CheckConstraint("CK_GateCameras_Direction", "[Direction] IN ('IN','OUT')");
                    table.ForeignKey(
                        name: "FK_GateCameras_ParkingDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "ParkingDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GateCameras_GateCode",
                table: "GateCameras",
                column: "GateCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GateCameras");

            migrationBuilder.DropColumn(
                name: "GateVerifiedUtc",
                table: "ParkingLots");
        }
    }
}
