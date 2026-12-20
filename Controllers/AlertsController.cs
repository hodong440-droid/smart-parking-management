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
public sealed class AlertsController(AppDbContext db, ParkingAlerts alerts) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Current(CancellationToken ct) =>
        Json(await alerts.ListAsync(User, null, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Read(int lotId, string kind, string revision, CancellationToken ct)
    {
        if (!ModelState.IsValid || lotId <= 0) return BadRequest();
        var current = (await alerts.ListAsync(User, lotId, ct)).SingleOrDefault(a => a.Kind == kind);
        if (current == null) return NotFound();
        if (current.Revision != revision) return Conflict();
        if (current.IsRead) return NoContent();
        var actor = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var read = await db.AlertReads.FindAsync([actor, lotId, kind], ct);
        if (read == null)
        {
            read = new AlertRead { UserId = actor, ParkingLotId = lotId, Kind = kind };
            db.AlertReads.Add(read);
        }
        read.Revision = current.Revision;
        read.ReadUtc = DateTime.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2627 or 2601 })
        {
            return Conflict();
        }
        return NoContent();
    }
}
