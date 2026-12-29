using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Admin + "," + UserRoles.Owner + "," + UserRoles.Staff)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LiveController(AppDbContext db, ReportingService reports, ParkingAlerts alerts) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Snapshot(int? lotId, string role, CancellationToken ct)
    {
        if (!ModelState.IsValid || !User.IsInRole(role)) return BadRequest();
        var admin = User.IsInRole(UserRoles.Admin);
        var staff = User.IsInRole(UserRoles.Staff);
        var scope = DashboardLots.For(db, User);
        var lots = await scope.WithCapacity().ToListAsync(ct);
        var ids = lots.Select(l => l.Id).ToList();
        if (lotId.HasValue && !ids.Contains(lotId.Value) || staff && ids.Count != 1) return NotFound();
        if (lotId.HasValue) ids = [lotId.Value];

        var now = DateTime.Now;
        var utc = DateTime.UtcNow;
        var sessions = db.ParkingSessions.AsNoTracking().Where(s => ids.Contains(s.ParkingLotId));
        var active = lots.Where(l => ids.Contains(l.Id)).SelectMany(l => l.Sessions).ToList();
        var parking = active.Count(s => s.Status == SessionStatuses.Parking);
        var paid = active.Count(s => s.Status == SessionStatuses.Paid);
        var inside = parking + paid;
        var states = lots.Select(l => {
            var state = Availability.For(l, utc);
            var opened=l.Status==ParkingLotStatuses.Approved && Availability.Open(l.OpenHours,now);
            var label=l.Status==ParkingLotStatuses.Suspended ? "Tạm đóng – không nhận xe mới" : !opened ? "Đã đóng cửa" : state.Label;
            return new { l.Id, label, bookableFree=opened && state.Verified ? state.Free : 0, visible=l.Status==ParkingLotStatuses.Approved || l.Status==ParkingLotStatuses.Suspended, state.Total, state.Free, used = state.Total - state.Free, state.Inside, state.Held, state.Blocked, state.Unreachable,
                percent = state.Total == 0 ? 0 : Math.Round(100d * (state.Total - state.Free) / state.Total, 1),
                approved = l.Status == ParkingLotStatuses.Approved, status = DisplayText.Label(l.Status), statusReason = l.Status == ParkingLotStatuses.Suspended ? l.StatusReason : null };
        }).ToList();
        var approvedStates = states.Where(s => s.visible).ToList();
        var totalBookable = approvedStates.Sum(s => s.bookableFree);
        var totalCap = approvedStates.Sum(s => s.Total);
        var totalFree = approvedStates.Sum(s => s.Free);
        var totalUsed = totalCap - totalFree;
        var totalBlocked = approvedStates.Sum(s => s.Blocked);
        var totalHeld = approvedStates.Sum(s => s.Held);
        var totalInside = approvedStates.Sum(s => s.Inside);
        var totalUnreachable = approvedStates.Sum(s => s.Unreachable);
        int? unread = admin ? null : (await alerts.FromLotsAsync(User, lots, ct)).Count(a => !a.IsRead);
        if (staff)
        {
            var shift = await reports.GetParkingRevenueAsync(ids, now);
            return Json(new { states, unread, parking, paid, shift.TodayRevenue, shift.MorningRevenue,
                shift.AfternoonRevenue, shift.NightRevenue });
        }

        var total = await sessions.CountAsync(ct);
        var rev = await reports.GetParkingRevenueAsync(ids, now);
        var start = now.Date.AddDays(-6);
        var counts = admin ? null : await sessions.Where(s => s.CheckInAt >= start && s.CheckInAt < now.Date.AddDays(1))
            .GroupBy(s => s.CheckInAt.Date).Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Date, g => g.Count, ct);
        var planRevenue = admin ? await db.ServiceRenewals.Where(r => r.Source == RenewalSources.DemoRenewal)
            .SumAsync(r => (decimal?)r.Amount, ct) ?? 0m : 0m;
        return Json(new { states, unread, parking, paid, inside, total, planRevenue, totalCap, totalFree, totalUsed,
            totalInside, totalHeld, totalBlocked, totalUnreachable, totalBookable, rev.TodayRevenue, rev.MonthRevenue,
            rev.TotalVerifiedRevenue, rev.MorningRevenue, rev.AfternoonRevenue, rev.NightRevenue,
            rev.ChartLabels, rev.ChartValues, chartCounts = counts == null ? null :
                Enumerable.Range(0, 7).Select(i => counts.GetValueOrDefault(start.AddDays(i))) });
    }
}
