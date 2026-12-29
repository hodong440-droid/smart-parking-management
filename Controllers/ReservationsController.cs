using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Admin + "," + UserRoles.Owner + "," + UserRoles.Staff)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReservationsController(AppDbContext db) : Controller
{
    public record LotChoice(int Id, string Name);
    public record Row(long Id, string Lot, string? Plate, string Status, DateTime CreatedUtc,
        DateTime ExpiresUtc, decimal DepositAmount, string? DepositStatus, decimal DepositCredit,
        decimal DepositRefund, long? SessionId);
    public record Page(IReadOnlyList<LotChoice> Lots, int? LotId, string? Status, int Number, bool More,
        int Count, int Active, int Expired, decimal HeldDeposit, decimal CreditedDeposit, decimal RefundedDeposit,
        decimal ForfeitedDeposit, IReadOnlyList<Row> Rows, bool Admin);

    [HttpGet]
    public async Task<IActionResult> Index(int? lotId, string? status, int number = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || number is < 1 or > 1000000 ||
            status is not (null or "" or Reservation.Held or Reservation.Arrived or Reservation.Used or Reservation.Expired or Reservation.Cancelled))
            return BadRequest();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)) return Forbid();
        var admin = User.IsInRole(UserRoles.Admin);
        var role = admin ? UserRoles.Admin : User.IsInRole(UserRoles.Owner) ? UserRoles.Owner : UserRoles.Staff;
        if (!await db.Users.AnyAsync(u => u.Id == uid && u.Role == role && u.IsActive, ct)) return Forbid();
        var lots = await DashboardLots.For(db, User).OrderBy(l => l.Id)
            .Select(l => new LotChoice(l.Id, l.Name)).ToListAsync(ct);
        if (lotId.HasValue && !lots.Any(l => l.Id == lotId)) return NotFound();
        var visibleIds = lots.Where(l => !lotId.HasValue || l.Id == lotId).Select(l => l.Id).ToList();
        var utc = DateTime.UtcNow;
        var all = db.Reservations.AsNoTracking().Where(r => visibleIds.Contains(r.ParkingLotId));
        var summary = await all.GroupBy(_ => 1).Select(g => new {
            Count = g.Count(),
            Active = g.Count(r => r.Status == Reservation.Arrived || (r.Status == Reservation.Held && r.ExpiresUtc > utc)),
            Expired = g.Count(r => r.Status == Reservation.Expired || (r.Status == Reservation.Held && r.ExpiresUtc <= utc)),
            Held = g.Sum(r => r.DepositStatus == Reservation.DepositHeld && (r.Status == Reservation.Arrived || r.ExpiresUtc > utc) ? r.DepositAmount : 0m),
            Credit = g.Sum(r => r.DepositCredit),
            Refund = g.Sum(r => r.DepositRefund),
            Forfeited = g.Sum(r => r.DepositStatus == Reservation.DepositForfeited ||
                (r.Status == Reservation.Held && r.ExpiresUtc <= utc && r.DepositStatus == Reservation.DepositHeld) ? r.DepositAmount : 0m)
        }).SingleOrDefaultAsync(ct);
        var projected = all.Select(r => new {
            Reservation = r,
            EffectiveStatus = r.Status == Reservation.Held && r.ExpiresUtc <= utc ? Reservation.Expired : r.Status,
            EffectiveDeposit = r.Status == Reservation.Held && r.ExpiresUtc <= utc && r.DepositStatus == Reservation.DepositHeld ?
                Reservation.DepositForfeited : r.DepositStatus
        });
        if (!string.IsNullOrEmpty(status)) projected = projected.Where(r => r.EffectiveStatus == status);
        const int size = 25;
        var rows = await projected.OrderByDescending(r => r.Reservation.Id)
            .Skip((number - 1) * size).Take(size + 1)
            .Select(r => new Row(r.Reservation.Id, r.Reservation.ParkingLot.Name,
                admin ? null : r.Reservation.Plate, r.EffectiveStatus, r.Reservation.CreatedUtc,
                r.Reservation.ExpiresUtc, r.Reservation.DepositAmount, r.EffectiveDeposit,
                r.Reservation.DepositCredit, r.Reservation.DepositRefund, admin ? null : r.Reservation.SessionId))
            .ToListAsync(ct);
        return View(new Page(lots, lotId, status, number, rows.Count > size,
            summary?.Count ?? 0, summary?.Active ?? 0, summary?.Expired ?? 0,
            summary?.Held ?? 0, summary?.Credit ?? 0, summary?.Refund ?? 0, summary?.Forfeited ?? 0,
            rows.Take(size).ToList(), admin));
    }
}
