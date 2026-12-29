using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
            .Where(l => l.Status == ParkingLotStatuses.Approved || l.Status == ParkingLotStatuses.Suspended)
            .OrderBy(l => l.Id).ToListAsync(ct);
        return Json(lots.Select(l => new { l.Id, revision = LotTerms.Revision(l), total = pricing.EstimateStay(l, minutes) }));
    }

    [HttpGet]
    public IActionResult Privacy() => View();

    [HttpGet]
    public async Task<IActionResult> About() => View(await Lots());

    [HttpGet]
    public async Task<IActionResult> Contact() => View(await Lots());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("PublicLookup")]
    public async Task<IActionResult> Contact(string? fullName, string? phone, string? topic, int? lotId, string? message)
    {
        var name = fullName?.Trim() ?? string.Empty;
        var cleanPhone = System.Text.RegularExpressions.Regex.Replace(phone ?? string.Empty, @"[\s\.\-]", "");
        var content = message?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 100 || !System.Text.RegularExpressions.Regex.IsMatch(cleanPhone, @"^0\d{9}$") || content.Length is < 10 or > 1000)
        {
            TempData["Error"] = "Vui lòng nhập họ tên (2–100 ký tự), số điện thoại di động 10 chữ số và nội dung từ 10 ký tự.";
            ViewBag.FormName = name;
            ViewBag.FormPhone = phone;
            ViewBag.FormTopic = topic;
            ViewBag.FormLotId = lotId;
            ViewBag.FormMessage = content;
            return View(await Lots());
        }

        TempData["Success"] = "Mô phỏng biểu mẫu liên hệ (D07): bản demo đồ án không lưu trữ hay gửi yêu cầu này đi. Để liên hệ thật, vui lòng dùng SĐT/Zalo 0823 757 789.";
        return RedirectToAction(nameof(Contact));
    }

    private async Task<List<ParkingLot>> Lots()
    {
        var lots = await _context.ParkingLots.AsNoTracking()
            .Where(l => l.Status == ParkingLotStatuses.Approved || l.Status == ParkingLotStatuses.Suspended)
            .WithCapacity().OrderBy(l => l.Id).ToListAsync();
        var utc = DateTime.UtcNow;
        var states = lots.ToDictionary(l => l.Id, l => Availability.For(l, utc));
        ViewBag.Availability = states;
        ViewBag.PublicLots = lots.Select(l => {
            var state = states[l.Id];
            var suspended = l.Status == ParkingLotStatuses.Suspended;
            var open = !suspended && Availability.Open(l.OpenHours, utc.ToLocalTime());
            var label = suspended ? "Tạm đóng – không nhận xe mới" : (open ? state.Label : "Đã đóng cửa");
            return new PublicLot(l.Id, LotTerms.Revision(l), open, state.Verified,
                state.Free, label, state.Total, state.Total - state.Free,
                state.Inside, state.Held, state.Blocked, state.Unreachable, suspended, suspended ? l.StatusReason : null);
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

    public record PublicLot(int Id, string Revision, bool Open, bool Verified, int Free, string Label, int Total, int Used,
        int Inside = 0, int Held = 0, int Blocked = 0, int Unreachable = 0, bool Suspended = false, string? StatusReason = null)
    {
        public bool Accepting => !Suspended && Open && Verified && Free > 0;
        public int BookableFree => Accepting ? Free : 0;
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
        var utc = DateTime.UtcNow;
        var state = Availability.For(lot,utc);
        // Physical cells can still be empty when all remaining capacity is reserved.
        var accepting = Availability.Open(lot.OpenHours,utc.ToLocalTime()) && state.Verified;
        var free = accepting ? state.Free : 0;
        ViewBag.FreeForArrival = free;
        ViewBag.IndoorState = state;
        Response.Headers["X-Free-For-Arrival"] = free.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var usable=state.Candidates.Select(c=>c.Id).ToHashSet();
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
        var occupiedSlots=lot.Sessions.Where(x=>x.SlotId.HasValue).Select(x=>x.SlotId!.Value).ToHashSet();
        var cells=lot.MapCells
            .Select(c => new { c.Id, c.Floor, c.Row, c.Col, c.CellType, c.SlotCode, c.Zone, c.Status, HasVehicle=occupiedSlots.Contains(c.Id) })
            .ToList();

        return Json(cells);
    }

    public IActionResult Error() => View(new ErrorViewModel {RequestId=HttpContext.TraceIdentifier});
}
