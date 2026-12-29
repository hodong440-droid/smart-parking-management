using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class D24GateOnlyDefaultsAndStatuses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "UsesMap",
                table: "ParkingLots",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldDefaultValue: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservations_DepositStatus",
                table: "Reservations",
                sql: "[DepositStatus] IS NULL OR [DepositStatus] COLLATE Latin1_General_100_BIN2 IN ('HELD','APPLIED','REFUNDED','FORFEITED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reservations_Status",
                table: "Reservations",
                sql: "[Status] COLLATE Latin1_General_100_BIN2 IN ('HELD','ARRIVED','USED','EXPIRED','CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentTransactions_Status",
                table: "PaymentTransactions",
                sql: "[Status] COLLATE Latin1_General_100_BIN2 IN ('PENDING','COMPLETED','FAILED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParkingSessions_Status",
                table: "ParkingSessions",
                sql: "[Status] COLLATE Latin1_General_100_BIN2 IN ('PARKING','PAID','COMPLETED','EXPIRED','CANCELLED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParkingLots_Status",
                table: "ParkingLots",
                sql: "[Status] COLLATE Latin1_General_100_BIN2 IN ('PENDING','APPROVED','REJECTED','SUSPENDED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ParkingDevices_Status",
                table: "ParkingDevices",
                sql: "[Status] COLLATE Latin1_General_100_BIN2 IN ('ONLINE','OFFLINE','MAINTENANCE')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Incidents_Status",
                table: "Incidents",
                sql: "[Status] COLLATE Latin1_General_100_BIN2 IN ('OPEN','IN_PROGRESS','RESOLVED')");
            // Legacy hardware is not deployed; simulated barrier state is a gate-operation result, not this health flag.
            // Preserve each record and audit the transition. Down never silently reactivates retired hardware.
            migrationBuilder.Sql(@"
UPDATE d SET [Status] = N'OFFLINE'
OUTPUT SYSUTCDATETIME(), NEWID(), NULL, N'SYSTEM', inserted.ParkingLotId,
       N'Device.Edit', N'ParkingDevice', inserted.Id, N'D24: Ngừng thiết bị vật lý chưa triển khai',
       N'Status: ONLINE -> OFFLINE', N'SUCCESS'
INTO dbo.AuditEvents (OccurredUtc, CorrelationId, ActorId, ActorRole, ParkingLotId, Action, TargetType, TargetId, Reason, Changes, Result)
FROM dbo.ParkingDevices AS d
JOIN dbo.ParkingLots AS l ON l.Id = d.ParkingLotId
WHERE l.UsesMap = 0 AND d.DeviceType IN (N'BARRIER', N'SENSOR') AND d.Status = N'ONLINE';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservations_DepositStatus",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reservations_Status",
                table: "Reservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentTransactions_Status",
                table: "PaymentTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ParkingSessions_Status",
                table: "ParkingSessions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ParkingLots_Status",
                table: "ParkingLots");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ParkingDevices_Status",
                table: "ParkingDevices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Incidents_Status",
                table: "Incidents");

            migrationBuilder.AlterColumn<bool>(
                name: "UsesMap",
                table: "ParkingLots",
                type: "bit",
                nullable: false,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldDefaultValue: false);
        }
    }
}
