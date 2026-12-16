using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class PhaseThreePricingReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSimulated",
                table: "PaymentTransactions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AppliedExitWindowMinutes",
                table: "ParkingSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AppliedGraceMinutes",
                table: "ParkingSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AppliedMaxDailyPrice",
                table: "ParkingSessions",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AppliedPricePerUnit",
                table: "ParkingSessions",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AppliedUnitMinutes",
                table: "ParkingSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PricingVersion",
                table: "ParkingSessions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ServiceRenewals",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParkingLotId = table.Column<int>(type: "int", nullable: false),
                    PackageId = table.Column<int>(type: "int", nullable: true),
                    PackageName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Periods = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PreviousExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NewExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsSimulated = table.Column<bool>(type: "bit", nullable: false),
                    ActorId = table.Column<int>(type: "int", nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceRenewals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceRenewals_ParkingLots_ParkingLotId",
                        column: x => x.ParkingLotId,
                        principalTable: "ParkingLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceRenewals_ServicePackages_PackageId",
                        column: x => x.PackageId,
                        principalTable: "ServicePackages",
                        principalColumn: "PackageId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRenewals_PackageId",
                table: "ServiceRenewals",
                column: "PackageId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRenewals_ParkingLotId_CreatedAt",
                table: "ServiceRenewals",
                columns: new[] { "ParkingLotId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceRenewals_RequestId",
                table: "ServiceRenewals",
                column: "RequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceRenewals");

            migrationBuilder.DropColumn(
                name: "IsSimulated",
                table: "PaymentTransactions");

            migrationBuilder.DropColumn(
                name: "AppliedExitWindowMinutes",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "AppliedGraceMinutes",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "AppliedMaxDailyPrice",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "AppliedPricePerUnit",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "AppliedUnitMinutes",
                table: "ParkingSessions");

            migrationBuilder.DropColumn(
                name: "PricingVersion",
                table: "ParkingSessions");
        }
    }
}
