using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Migrations
{
    /// <inheritdoc />
    public partial class TicketlessParking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CollectedById",
                table: "PaymentTransactions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Method",
                table: "PaymentTransactions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhoneKey",
                table: "ParkingSessions",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE s SET PhoneKey = r.PhoneKey
                FROM ParkingSessions s INNER JOIN Reservations r ON r.SessionId = s.Id
                WHERE r.Status = 'USED' AND r.Plate = s.LicensePlateNormalized
                  AND r.ParkingLotId = s.ParkingLotId AND s.Status IN ('PARKING','PAID');
                """);

            migrationBuilder.CreateTable(
                name: "GatePhotos",
                columns: table => new
                {
                    SessionId = table.Column<long>(type: "bigint", nullable: false),
                    Jpeg = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GatePhotos", x => x.SessionId);
                    table.ForeignKey(
                        name: "FK_GatePhotos_ParkingSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ParkingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GatePhotos");

            migrationBuilder.DropColumn(
                name: "CollectedById",
                table: "PaymentTransactions");

            migrationBuilder.DropColumn(
                name: "Method",
                table: "PaymentTransactions");

            migrationBuilder.DropColumn(
                name: "PhoneKey",
                table: "ParkingSessions");
        }
    }
}
