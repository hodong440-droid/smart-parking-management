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
    public async Task<IActionResult> Index(int minutes = PricingService.DefaultStayMinutes)
    {
        ViewBag.StayMinutes = PricingService.ValidStay(minutes) ? minutes : PricingService.DefaultStayMinutes;
        return View(await Lots());
    }

    [HttpGet, ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Quotes(int minutes, [FromServices] PricingService pricing, CancellationToken ct)
    {
        if (!ModelState.IsValid || !PricingService.ValidStay(minutes))
            return BadRequest(new { message = $"Nhập số phút từ 1 đến {PricingService.MaxStayMinutes}." });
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

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("Feedback"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Feedback([FromServices] FeedbackMail mail,
        [FromForm] string? message, [FromForm] string? replyTo, CancellationToken ct)
    {
        if (!mail.CanSend) return StatusCode(503);
        var content = message?.Trim();
        if (string.IsNullOrEmpty(content) || content.Length > FeedbackMail.MaxLength)
            return BadRequest(new { message = "Vui lòng kiểm tra nội dung góp ý." });
        var email = FeedbackMail.Address(replyTo);
        if (!string.IsNullOrWhiteSpace(replyTo) && (replyTo.Length > 254 || email == null))
            return BadRequest(new { message = "Địa chỉ email nhận phản hồi chưa hợp lệ." });
        try
        {
            await mail.SendAsync(content, email, ct);
            return Ok(new { sent = true });
        }
        catch (Exception ex) when (ex is System.Net.Mail.SmtpException or OperationCanceledException or InvalidOperationException)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<HomeController>>()
                .LogWarning("Feedback delivery failed {Kind}, request {RequestId}", ex.GetType().Name, HttpContext.TraceIdentifier);
            return StatusCode(503);
        }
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

    [HttpGet]
    public IActionResult Guide() => View();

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

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error()
    {
        var failure = HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        if (failure != null)
            HttpContext.RequestServices.GetRequiredService<ILogger<HomeController>>()
                .LogError("Request failed {Kind}, request {RequestId}", failure.Error.GetType().Name, HttpContext.TraceIdentifier);
        return View(new ErrorViewModel {RequestId=HttpContext.TraceIdentifier});
    }
}
