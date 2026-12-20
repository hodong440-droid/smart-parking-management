using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Owner + "," + UserRoles.Staff)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class GateHistoryController(AppDbContext db) : Controller
{
    public record Row(long SessionId, string Lot, DateTime Time, bool IsExit, int? StaffId,
        string? Read, string Plate, int? Score, string? Reason);

    [HttpGet]
    public async Task<IActionResult> Index(string? plate, int page = 1, CancellationToken ct = default)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Forbid();
        var role = User.IsInRole(UserRoles.Owner) ? UserRoles.Owner : UserRoles.Staff;
        var cutoff = DateTime.Now.AddDays(-GateReading.RetentionDays);
        var records = db.GateReadings.AsNoTracking()
            .Where(r => r.Session.CheckOutAt == null || r.Session.CheckOutAt > cutoff)
            .Where(r => db.Users.Any(u => u.Id == userId && u.IsActive && u.Role == role &&
                (role == UserRoles.Owner ? r.Session.ParkingLot!.OwnerId == u.Id : r.Session.ParkingLotId == u.ParkingLotId)));

        var filter = (plate ?? "").Trim().ToUpperInvariant().Replace("-", "").Replace(".", "").Replace(" ", "");
        if (filter.Length > 12 || page < 1 || page > 1000000) return BadRequest();
        if (filter.Length > 0)
            records = records.Where(r => r.ConfirmedPlate == filter || r.OcrPlate == filter);

        const int size = 25;
        var rows = await records.OrderByDescending(r => r.RecordedUtc).ThenByDescending(r => r.SessionId)
            .ThenByDescending(r => r.IsExit).Skip((page - 1) * size).Take(size + 1)
            .Select(r => new Row(r.SessionId, r.Session.ParkingLot!.Name, r.RecordedUtc, r.IsExit,
                r.StaffId, r.OcrPlate, r.ConfirmedPlate, r.Confidence, r.Reason)).ToListAsync(ct);
        ViewBag.Filter = filter;
        ViewBag.Number = page;
        ViewBag.More = rows.Count > size;
        return View(rows.Take(size).ToList());
    }
}
