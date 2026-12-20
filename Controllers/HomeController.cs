using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index() => View(await Lots());

    [HttpGet, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Quotes(int minutes, [FromServices] PricingService pricing, CancellationToken ct)
    {
        if (!ModelState.IsValid || minutes is < 1 or > 1440)
            return BadRequest(new { message = "Nhập số phút từ 1 đến 1.440." });
        var lots = await _context.ParkingLots.AsNoTracking()
            .Where(l => l.Status == ParkingLotStatuses.Approved).OrderBy(l => l.Id).ToListAsync(ct);
        return Json(lots.Select(l => new { l.Id, revision = LotTerms.Revision(l), total = pricing.EstimateStay(l, minutes) }));
    }

    [HttpGet]
    public IActionResult About() => View();

    private async Task<List<ParkingLot>> Lots()
    {
        var lots=await _context.ParkingLots.AsNoTracking().Where(l=>l.Status==ParkingLotStatuses.Approved)
            .WithCapacity().OrderBy(l=>l.Id).ToListAsync();
        var utc = DateTime.UtcNow;
        var states = lots.ToDictionary(l => l.Id, l => Availability.For(l, utc));
        ViewBag.Availability = states;
        ViewBag.PublicLots = lots.Select(l => {
            var state = states[l.Id];
            var open = Availability.Open(l.OpenHours, utc.ToLocalTime());
            return new PublicLot(l.Id, LotTerms.Revision(l), open, state.Verified,
                state.Free, open ? state.Label : "Đã đóng cửa");
        }).ToDictionary(l => l.Id);
        return lots;
    }

    [HttpGet]
    public async Task<IActionResult> Map(int? lotId=null)
    {
        ViewBag.TargetLotId=lotId;
        return View(await Lots());
    }

    [HttpGet]
    public async Task<IActionResult> Pricing() => View(await Lots());

    public record PublicLot(int Id, string Revision, bool Open, bool Verified, int Free, string Label)
    {
        public bool Accepting => Open && Verified && Free > 0;
    }

    [HttpGet, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Capacity()
    {
        await Lots();
        return Json(((Dictionary<int, PublicLot>)ViewBag.PublicLots).Values);
    }

    private async Task<ParkingLot?> Indoor(int id)
    {
        var lot=await _context.ParkingLots.AsNoTracking().WithCapacity()
            .SingleOrDefaultAsync(p=>p.Id==id && p.UsesMap && p.Status==ParkingLotStatuses.Approved);
        if(lot==null) return null;
        var usable=Availability.For(lot,DateTime.UtcNow).Candidates.Select(c=>c.Id).ToHashSet();
        foreach(var cell in lot.MapCells.Where(c=>c.CellType==MapCellTypes.Slot && !usable.Contains(c.Id)))
            if(cell.Status==SlotStatuses.Available)
                cell.Status=lot.Sessions.Any(s=>s.SlotId==cell.Id) ? SlotStatuses.Occupied : SlotStatuses.Maintenance;
        return lot;
    }

    [HttpGet]
    public async Task<IActionResult> IndoorMap(int id)
    {
        var lot = await Indoor(id);
        if (lot == null || lot.MapRows <= 0)
        {
            TempData["Error"] = "Bãi đỗ này chưa có bản đồ CAD nội bộ.";
            return RedirectToAction(nameof(Map));
        }

        return View(lot);
    }

    [HttpGet]
    public async Task<IActionResult> GetIndoorMapState(int id)
    {
        var lot=await Indoor(id);
        if(lot==null) return NotFound();
        var cells=lot.MapCells
            .Select(c => new { c.Id, c.Floor, c.Row, c.Col, c.CellType, c.SlotCode, c.Zone, c.Status })
            .ToList();

        return Json(cells);
    }

    public IActionResult Error() => View(new ErrorViewModel {RequestId=HttpContext.TraceIdentifier});
}
