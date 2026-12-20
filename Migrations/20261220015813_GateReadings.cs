using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class GateReadings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GateReadings",
                columns: table => new
                {
                    SessionId = table.Column<long>(type: "bigint", nullable: false),
                    IsExit = table.Column<bool>(type: "bit", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffId = table.Column<int>(type: "int", nullable: true),
                    RecordedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OcrPlate = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                    ConfirmedPlate = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Confidence = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GateReadings", x => new { x.SessionId, x.IsExit });
                    table.ForeignKey(
                        name: "FK_GateReadings_ParkingSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ParkingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GateReadings_RecordedUtc",
                table: "GateReadings",
                column: "RecordedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_GateReadings_RequestId",
                table: "GateReadings",
                column: "RequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GateReadings");
        }
    }
}
