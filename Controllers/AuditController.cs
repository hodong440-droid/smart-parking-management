using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Admin + "," + UserRoles.Owner)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AuditController(AppDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AuditPage filter, CancellationToken ct)
    {
        var lots = db.ParkingLots.AsNoTracking();
        var records = db.AuditEvents.AsNoTracking();
        if (User.IsInRole(UserRoles.Owner))
        {
            int ownerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            lots = lots.Where(l => l.OwnerId == ownerId);
            records = records.Where(e => lots.Any(l => l.Id == e.ParkingLotId));
        }

        filter.Lots = await lots.OrderBy(l => l.Name).ToDictionaryAsync(l => l.Id, l => l.Name, ct);
        filter.Actions = await records.Select(e => e.Action).Distinct().OrderBy(a => a).ToListAsync(ct);
        if (filter.To == DateOnly.MaxValue || filter.From > filter.To)
            ModelState.AddModelError("", "Kiểm tra lại khoảng ngày.");
        if (!ModelState.IsValid) return View(filter);

        if (filter.LotId is int lotId) records = records.Where(e => e.ParkingLotId == lotId);
        if (filter.ActionCode != null) records = records.Where(e => e.Action == filter.ActionCode);
        if (filter.Correlation is Guid correlation) records = records.Where(e => e.CorrelationId == correlation);
        if (filter.From is DateOnly from)
        {
            var start = AuditPage.StartUtc(from);
            records = records.Where(e => e.OccurredUtc >= start);
        }
        if (filter.To is DateOnly to)
        {
            var end = AuditPage.StartUtc(to.AddDays(1));
            records = records.Where(e => e.OccurredUtc < end);
        }
        filter.Total = await records.CountAsync(ct);
        filter.Page = Math.Clamp(filter.Page, 1, filter.Pages);
        filter.Rows = await records.OrderByDescending(e => e.OccurredUtc).ThenByDescending(e => e.Id)
            .Skip((filter.Page - 1) * AuditPage.PageSize).Take(AuditPage.PageSize).ToListAsync(ct);
        return View(filter);
    }
}
