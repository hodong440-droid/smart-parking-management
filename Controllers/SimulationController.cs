using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Admin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SimulationController(AppDbContext db, SimulationGate gate, GateSimulation player) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (!gate.Enabled || !await gate.VerifiedAsync(db)) return NotFound();
        return View(await db.ParkingLots.AsNoTracking().Where(l => l.DemoLocation &&
            (l.Status == ParkingLotStatuses.Approved || l.Id == player.Snapshot.LotId)).OrderBy(l => l.Name).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> State() =>
        gate.Enabled && await gate.VerifiedAsync(db) ? Json(player.Snapshot) : NotFound();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(Guid run, bool confirmed, [FromServices] SimulationRestore restore)
    {
        if (!gate.Enabled || !await gate.VerifiedAsync(db)) return NotFound();
        if (!ModelState.IsValid || run == Guid.Empty || !confirmed) return BadRequest();
        var result = await player.RestoreAsync(run, int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), restore);
        return result == null ? Conflict("Kiểm tra mã lần chạy, tình trạng bãi và các sự cố liên quan. Dừng phát trước khi khôi phục.") : Json(result);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Control(string command, Guid run, int lotId, int speed, string scenario = "basic")
    {
        if (!gate.Enabled || !await gate.VerifiedAsync(db)) return NotFound();
        if (!ModelState.IsValid || speed is not (1 or 5 or 10)) return BadRequest();
        int cars = 1;
        if (command == "start")
        {
            var lot = await db.ParkingLots.AsNoTracking().WithCapacity().SingleOrDefaultAsync(l =>
                l.Id == lotId && l.DemoLocation && l.Status == ParkingLotStatuses.Approved);
            if (lot == null) return NotFound();
            var capacity = Availability.For(lot, DateTime.UtcNow);
            cars = scenario switch
            {
                "basic" => 3,
                "peak" => Math.Min(10, capacity.Free),
                "last" or "full" => capacity.Free,
                "ocr" or "lock" or "expired" or "hour1" or "hour3" or "hour24" => 1,
                _ => 0
            };
            if (!capacity.Verified || cars < 1 || capacity.Free < cars ||
                !Availability.Open(lot.OpenHours, DateTime.Now, scenario switch {
                    "last" => 10, "expired" => Reservation.DepositHoldMinutes, _ => 0 }))
                return BadRequest("Kiểm tra kịch bản, giờ mở cửa và số chỗ trống.");
            if (cars > 100) return BadRequest("Kịch bản hỗ trợ tối đa 100 chỗ trống.");
            if (scenario == "lock" && capacity.Held > 0)
                return BadRequest("Hãy xử lý các suất đang giữ trước khi diễn tập khóa bãi.");
        }
        var state = await player.ControlAsync(command, run, lotId, speed, scenario, cars);
        return state == null ? Conflict() : Json(state);
    }
}
