using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

public record LoginRow(long Id, DateTime Time, string Action, int Account, string? Name, int? Actor);
public record SecurityPage(DateTime From, DateTime To, string? Kind, int Page, int Total, int Failures,
    List<LoginRow> Locks, List<LoginRow> History);

[Authorize(Roles = UserRoles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SecurityController(AppDbContext db, LoginSecurity security) : Controller
{
    public const int PageSize = 20;
    private IQueryable<LoginRow> Rows(IQueryable<AuditEvent> events) =>
        events.OrderByDescending(e => e.Id).Select(e => new LoginRow(e.Id, e.OccurredUtc, e.Action,
            (int)e.TargetId, db.Users.Where(u => u.Id == e.TargetId).Select(u => u.FullName).FirstOrDefault(), e.ActorId));

    [HttpGet]
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string? kind, int page = 1,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var today = now.AddHours(7).Date;
        var end = to?.Date ?? today;
        var start = from?.Date ?? today.AddDays(-6);
        if (!ModelState.IsValid || start.Year < 1900 || end.Year > 9998 || start > end ||
            (kind != null && !LoginSecurity.Labels.ContainsKey(kind)))
        {
            TempData["Error"] = "Vui lòng kiểm tra khoảng ngày và loại sự kiện.";
            return RedirectToAction(nameof(Index));
        }
        var events = db.AuditEvents.AsNoTracking().Where(e => e.TargetType == "Login");
        var cutoff = now.AddMinutes(-LoginSecurity.Minutes);
        var locks = await Rows(events.Where(e => e.Action == LoginSecurity.Locked && e.OccurredUtc > cutoff &&
            db.Users.Any(u => u.Id == e.TargetId && u.IsActive) &&
            !events.Any(n => n.TargetId == e.TargetId && n.Id > e.Id && n.Action != LoginSecurity.Denied)))
            .ToListAsync(ct);
        var since = start.AddHours(-7);
        var until = end.AddDays(1).AddHours(-7);
        var history = events.Where(e => e.OccurredUtc >= since && e.OccurredUtc < until);
        if (kind != null) history = history.Where(e => e.Action == kind);
        var total = await history.CountAsync(ct);
        var failures = await history.CountAsync(e => e.Action == LoginSecurity.Failed || e.Action == LoginSecurity.Locked, ct);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)PageSize)));
        var rows = await Rows(history).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        return View(new SecurityPage(start, end, kind, page, total, failures, locks, rows));
    }

    [HttpPost]
    public async Task<IActionResult> Unlock(int id, long eventId, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Forbid();
        var ok = await security.UnlockAsync(id, eventId, actor, ct);
        TempData[ok ? "Success" : "Error"] = ok ? "Đã mở khóa đăng nhập." : "Khóa đã hết hạn hoặc trạng thái đã thay đổi.";
        return RedirectToAction(nameof(Index));
    }
}
