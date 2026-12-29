using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Owner + "," + UserRoles.Staff)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VisitsController(AppDbContext db) : Controller
{
    public record Visit(long Id, long VehicleId, string Plate, string Lot, DateTime Entry,
        DateTime? Exit, decimal Paid, string Status)
    {
        public string Code => $"XE{VehicleId:D6}";
        public string Label => Helpers.DisplayText.Label(Status);
    }
    public record Results(string Query, int Number, bool More, IReadOnlyList<Visit> Rows);
    public record Step(DateTime At, string Title, string Detail);
    public record Timeline(Visit Visit, IEnumerable<Step> Steps, List<string> Notices);

    private IQueryable<ParkingSession> VisibleSessions()
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = User.IsInRole(UserRoles.Owner) ? UserRoles.Owner : UserRoles.Staff;
        return db.ParkingSessions.AsNoTracking().Where(s => db.Users.Any(u =>
            u.Id == id && u.Role == role && u.IsActive &&
            (role == UserRoles.Owner ? s.ParkingLot!.OwnerId == u.Id : s.ParkingLotId == u.ParkingLotId)));
    }

    private static IQueryable<Visit> Summary(IQueryable<ParkingSession> sessions) =>
        sessions.Select(s => new Visit(s.Id, s.VehicleId, s.LicensePlateNormalized, s.ParkingLot!.Name,
            s.CheckInAt, s.CheckOutAt, s.AmountPaid, s.Status));

    [HttpGet]
    public async Task<IActionResult> Index(string? q, int number = 1, CancellationToken ct = default)
    {
        const int size = 20;
        if (!ModelState.IsValid || number is < 1 or > 1000000) return BadRequest();
        var query = q?.Trim().ToUpperInvariant() ?? "";
        var sessions = VisibleSessions();
        if (query.Length > 0)
        {
            var vehicle = query.StartsWith("XE", StringComparison.Ordinal);
            var digits = vehicle ? query[2..] : query.StartsWith('#') ? query[1..] : query;
            if (query.Length > 21 || !digits.All(char.IsAsciiDigit) || !long.TryParse(digits, out var id) || id <= 0)
            {
                ModelState.AddModelError("q", "Nhập mã xe dạng XE000123 hoặc số lượt dạng #123.");
                return View(new Results(query, 1, false, []));
            }
            sessions = vehicle ? sessions.Where(s => s.VehicleId == id) : sessions.Where(s => s.Id == id);
        }
        var rows = await Summary(sessions.OrderByDescending(s => s.CheckInAt).ThenByDescending(s => s.Id)
            .Skip((number - 1) * size).Take(size + 1)).ToListAsync(ct);
        return View(new Results(query, number, rows.Count > size, rows.Take(size).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(long id, CancellationToken ct)
    {
        var scoped = VisibleSessions().Where(s => s.Id == id);
        var visit = await Summary(scoped).SingleOrDefaultAsync(ct);
        if (visit == null) return NotFound();

        var steps = new List<Step>();
        var notes = new List<string>();
        static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        var holds = await db.Reservations.Where(r => scoped.Any(s => s.Id == r.SessionId &&
                s.ParkingLotId == r.ParkingLotId && s.LicensePlateNormalized == r.Plate))
            .Select(r => new { r.CreatedUtc, r.ArrivedUtc, r.IsDemo }).ToListAsync(ct);
        foreach (var hold in holds)
        {
            steps.Add(new(Local(hold.CreatedUtc), "Giữ chỗ", hold.IsDemo ? "Lộ trình mẫu" : visit.Lot));
            if (hold.ArrivedUtc is DateTime arrival)
                steps.Add(new(Local(arrival), "Đến cổng", visit.Lot));
        }
        steps.Add(new(visit.Entry, "Nhận xe", visit.Plate));
        var slots = await db.AuditEvents.Where(a => a.TargetType == nameof(ParkingSession) &&
                a.TargetId == id && a.Result == "SUCCESS" && (a.Action == "Session.Assign" || a.Action == "Session.Slot") &&
                scoped.Any(s => s.ParkingLotId == a.ParkingLotId))
            .OrderBy(a => a.Id).Select(a => new { a.Action, a.OccurredUtc, a.Changes }).ToListAsync(ct);
        foreach (var slot in slots)
            steps.Add(new(Local(slot.OccurredUtc), slot.Action == "Session.Assign" ? "Gán ô" : "Cập nhật ô", slot.Changes));
        if (!slots.Any(a => a.Action == "Session.Assign") && await scoped.AnyAsync(s => s.ParkingLot!.UsesMap, ct))
            notes.Add("Chưa có nhật ký gán ô ban đầu cho lượt này.");

        var payments = await db.PaymentTransactions.Where(t => t.SessionId == id && t.Status == PaymentStatuses.Completed &&
                scoped.Any(s => s.Id == t.SessionId))
            .OrderBy(t => t.Id).Select(t => new { t.PaidAt, t.Amount, t.Method, t.IsSimulated }).ToListAsync(ct);
        foreach (var payment in payments)
        {
            var method = payment.Method switch {
                "CASH" => "Tiền mặt", "TRANSFER" => "Chuyển khoản", "ONLINE" => "Trực tuyến", "DEPOSIT" => "Cọc đối trừ", _ => "Chưa rõ phương thức"
            };
            if (payment.PaidAt is DateTime at)
                steps.Add(new(at, "Thu phí", $"{payment.Amount:N0} đ · {method}" + (payment.IsSimulated ? " · Mô phỏng" : "")));
            else notes.Add($"Khoản thu {payment.Amount:N0} đ chưa có thời điểm thanh toán.");
        }
        if (visit.Paid != payments.Sum(p => p.Amount))
            notes.Add("Tổng tiền của lượt và các khoản thu đã ghi nhận chưa khớp. Cần đối soát.");
        if (visit.Exit is DateTime exit) steps.Add(new(exit, "Xe ra", visit.Lot));
        return View(new Timeline(visit, steps.OrderBy(s => s.At), notes));
    }
}
