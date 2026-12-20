using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Staff)]
public class StaffController : Controller
{
    private readonly AppDbContext _context;
    private readonly PricingService _pricing;
    private readonly ParkingOperations _ops;

    public StaffController(AppDbContext context, PricingService pricing, ParkingOperations ops)
    {
        _context = context;
        _pricing = pricing;
        _ops = ops;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<User?> GetCurrentStaffAsync()
    {
        return await _context.Users
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.MapCells)
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.Devices)
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.ServicePackage)
            .FirstOrDefaultAsync(u => u.Id == CurrentUserId && u.IsActive);
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? status = null, string? search = null, string? reconcile = null, int sessionPage = 1)
    {
        var staff = await GetCurrentStaffAsync();
        if (staff?.AssignedParkingLot == null)
        {
            return View("NoAssignedLot");
        }

        var now = DateTime.Now;
        var utc = DateTime.UtcNow;
        var lot = await _ops.Lot(staff.AssignedParkingLot.Id);
        ViewBag.Capacity = Availability.For(lot, utc);
        ViewBag.Holds = lot.Reservations.Where(r=>r.Active(utc)).OrderBy(r=>r.ExpiresUtc).ToList();
        var currentShift = ShiftSchedule.At(now);
        var (morningWin, afternoonWin, nightWin) = ShiftSchedule.OperationalDay(now);
        ViewBag.CurrentShift = currentShift;
        ViewBag.StaffShift = staff.Shift ?? ShiftSchedule.MorningLabel;
        ViewBag.CarryOverCount = lot.Sessions.Count(s => s.CheckInAt < currentShift.Start);
        // Reconstruct each handover from entry and exit times, independently of the current activity page.
        var firstBoundary = currentShift.Start.AddHours(-16);
        var handoverCars = await _context.ParkingSessions.AsNoTracking()
            .Where(s => s.ParkingLotId == lot.Id && s.CheckInAt < currentShift.Start &&
                (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid ||
                 (s.Status == SessionStatuses.Completed && s.CheckOutAt > firstBoundary)))
            .OrderByDescending(s => s.CheckInAt)
            .Select(s => new HandoverCar(s.Id, s.LicensePlateNormalized, s.CheckInAt, s.CheckOutAt))
            .ToListAsync();
        ViewBag.Handovers = ShiftSchedule.Handovers(currentShift, handoverCars);
        ViewBag.ReviewCount = lot.Sessions.Count(s => s.NeedsReview);
        ViewBag.OpenIncidents = await _context.Incidents.AsNoTracking()
            .Where(i => i.ParkingLotId == lot.Id && (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress))
            .OrderBy(i => i.CreatedUtc)
            .ToListAsync();

        var shiftTxs = await _context.PaymentTransactions.AsNoTracking()
            .Where(t => t.Session != null && t.Session.ParkingLotId == lot.Id &&
                t.Status == PaymentStatuses.Completed && t.PaidAt.HasValue &&
                t.PaidAt.Value >= morningWin.Start && t.PaidAt.Value < nightWin.End)
            .Select(t => new { PaidAt = t.PaidAt!.Value, t.Amount })
            .ToListAsync();
        ViewBag.ShiftMorningRev = shiftTxs.Where(t => morningWin.Contains(t.PaidAt)).Sum(t => t.Amount);
        ViewBag.ShiftAfternoonRev = shiftTxs.Where(t => afternoonWin.Contains(t.PaidAt)).Sum(t => t.Amount);
        ViewBag.ShiftNightRev = shiftTxs.Where(t => nightWin.Contains(t.PaidAt)).Sum(t => t.Amount);

        if (!string.IsNullOrWhiteSpace(reconcile))
        {
            var term = reconcile.Trim();
            ViewBag.ReconcileTerm = term;
            var results = new List<string>();
            if (Guid.TryParse(term, out var guid))
            {
                var matchedHolds = await _context.Reservations.AsNoTracking()
                    .Where(r => r.ParkingLotId == lot.Id && (r.Code == guid || r.RequestId == guid))
                    .ToListAsync();
                foreach (var r in matchedHolds)
                    results.Add($"Suất đặt #{r.Id} · Biển {r.Plate} · Trạng thái {DisplayText.Label(r.Status)} · Hạn {DateTime.SpecifyKind(r.ExpiresUtc, DateTimeKind.Utc).ToLocalTime():dd/MM HH:mm:ss}");
            }
            var matchedTxs = await _context.PaymentTransactions.AsNoTracking()
                .Include(t => t.Session)
                .Where(t => t.Session != null && t.Session.ParkingLotId == lot.Id && t.PaymentRef == term)
                .ToListAsync();
            foreach (var t in matchedTxs)
                results.Add($"Giao dịch {t.PaymentRef} · Lượt #{t.SessionId} ({t.Session!.LicensePlateNormalized}) · {t.Amount:N0}đ · {(t.Status == "PENDING" ? "Chờ thanh toán" : DisplayText.Label(t.Status))} ({DisplayText.Label(t.Method)})");

            var normPlate = PlateHelper.Normalize(term);
            if (normPlate.Length >= 5)
            {
                var recentPlateSessions = await _context.ParkingSessions.AsNoTracking()
                    .Where(s => s.ParkingLotId == lot.Id && s.LicensePlateNormalized == normPlate)
                    .OrderByDescending(s => s.Id).Take(3).ToListAsync();
                foreach (var s in recentPlateSessions)
                    results.Add($"Lượt #{s.Id} · Biển {s.LicensePlateNormalized} · {DisplayText.Label(s.Status)} · Vào {s.CheckInAt:dd/MM HH:mm} · Đã thu {s.AmountPaid:N0}đ");

                var recentPlateHolds = await _context.Reservations.AsNoTracking()
                    .Where(r => r.ParkingLotId == lot.Id && r.Plate == normPlate)
                    .OrderByDescending(r => r.Id).Take(3).ToListAsync();
                foreach (var r in recentPlateHolds)
                    results.Add($"Suất đặt #{r.Id} · Biển {r.Plate} · {DisplayText.Label(r.Status)} · Hạn {DateTime.SpecifyKind(r.ExpiresUtc, DateTimeKind.Utc).ToLocalTime():dd/MM HH:mm:ss}");
            }
            ViewBag.ReconcileResults = results;
        }

        var query = _context.ParkingSessions
            .Where(s => s.ParkingLotId == lot.Id)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(s => s.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = PlateHelper.Normalize(search);
            if (term.StartsWith("XE") && long.TryParse(term[2..], out var vehicleId))
                query = query.Where(s => s.VehicleId == vehicleId);
            else
                query = query.Where(s => s.LicensePlateNormalized.Contains(term));
        }

        var (sessions, pagination) = await ReportPage.Sessions(query, sessionPage, "sessions");
        ViewBag.SessionPage = pagination;

        ViewBag.Lot = lot;
        ViewBag.SelectedStatus = status;
        ViewBag.Search = search;
        ViewBag.ParkingCount = await _context.ParkingSessions.CountAsync(s => s.ParkingLotId == lot.Id && s.Status == SessionStatuses.Parking);
        ViewBag.PaidCount = await _context.ParkingSessions.CountAsync(s => s.ParkingLotId == lot.Id && s.Status == SessionStatuses.Paid);
        var todayStart = DateTime.Today;
        ViewBag.TodayRevenue = await _context.PaymentTransactions.AsNoTracking()
            .Where(t => t.Session != null && t.Session.ParkingLotId == lot.Id &&
                t.Status == PaymentStatuses.Completed && t.PaidAt.HasValue &&
                t.PaidAt.Value >= todayStart && t.PaidAt.Value < todayStart.AddDays(1))
            .SumAsync(t => (decimal?)t.Amount) ?? 0m;

        ViewBag.CalculatedDues = sessions.ToDictionary(
            s => s.Id,
            s => s.Status is SessionStatuses.Parking or SessionStatuses.Paid && !_pricing.IsWithinExitWindow(s,lot,now) ? _pricing.CalculateRemainingDue(s, lot, now) : s.AmountDue);

        ViewBag.Cameras = lot.Devices
            .Where(d => d.DeviceType == DeviceTypes.CameraAnpr)
            .OrderBy(d => d.Id)
            .ToList();
        ViewBag.LatestInPlate = sessions.FirstOrDefault(s => s.Status == SessionStatuses.Parking)?.LicensePlateNormalized ?? "37A12345";
        ViewBag.LatestOutPlate = sessions.FirstOrDefault(s => s.Status == SessionStatuses.Completed || s.Status == SessionStatuses.Paid)?.LicensePlateNormalized ?? "37A56789";

        return View(sessions);
    }

    private async Task<int> StaffLot(int? expectedLotId = null)
    {
        var assigned = await _context.Users.AsNoTracking()
            .Where(u => u.Id == CurrentUserId && u.IsActive && u.Role == UserRoles.Staff)
            .Select(u => u.ParkingLotId)
            .SingleOrDefaultAsync() ?? throw new ParkingRule("Chưa được phân công.");
        if (expectedLotId.HasValue && expectedLotId.Value != assigned)
            throw new ParkingRule("Phân công bãi trực vừa thay đổi. Vui lòng tải lại trang cổng mới.");
        return assigned;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Arrival(Guid code, bool release = false, string? reason = null, int? expectedLotId = null)
    {
        var message = await _ops.Arrival(await StaffLot(expectedLotId), code, release, reason, CurrentUserId);
        if (Request.Headers.Accept.ToString()=="application/json") return Json(new {message});
        TempData["Success"]=message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveHold(Guid code, string decision, string? reason, int? expectedLotId = null)
    {
        var message = await _ops.ResolveHold(await StaffLot(expectedLotId), code, decision, reason, CurrentUserId);
        if (Request.Headers.Accept.ToString() == "application/json") return Json(new { message });
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportIncident(string kind, string? summary, int? expectedLotId = null)
    {
        var inc = await _ops.ReportIncident(await StaffLot(expectedLotId), kind, summary, CurrentUserId);
        TempData["Success"] = $"Đã mở sự cố #{inc.Id}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveIncident(long incidentId, Guid version, string resolution, string? conclusion, int? expectedLotId = null)
    {
        var message = await _ops.ResolveIncident(await StaffLot(expectedLotId), incidentId, version, resolution, conclusion, CurrentUserId);
        if (Request.Headers.Accept.ToString() == "application/json") return Json(new { message });
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GateCheckIn(string licensePlate,string? bookingCode,string? ocrPlate,string? reason,string? phone,string? snapshot,int? expectedLotId=null,Guid? requestId=null,int? confidence=null)
    {
        Guid? code=null;
        if(!string.IsNullOrWhiteSpace(bookingCode))
            code=Guid.TryParse(bookingCode.Trim(),out var parsed) ? parsed : throw new ParkingRule("Mã đặt chỗ không đúng.");
        byte[]? photo=null;
        if (!string.IsNullOrEmpty(snapshot))
        {
            if(snapshot.Length>280000) throw new ParkingRule("Ảnh quá lớn. Vui lòng chụp lại.");
            try { photo=Convert.FromBase64String(snapshot); }
            catch(FormatException) { throw new ParkingRule("Ảnh không hợp lệ."); }
            if(photo.Length<4 || photo[0]!=255 || photo[1]!=216 || photo[^2]!=255 || photo[^1]!=217)
                throw new ParkingRule("Ảnh không hợp lệ.");
        }
        var s=await _ops.Enter(await StaffLot(expectedLotId),licensePlate,code,
            new(CurrentUserId,ocrPlate,reason,requestId,confidence),phone:phone,photo:photo);
        TempData["Success"]=$"Xe {s.LicensePlateNormalized} · {s.VehicleCode} đã vào. " + (s.Slot==null ? "" : $"Gợi ý tầng {s.Slot.Floor} · ô {s.Slot.SlotCode}.");
        TempData["Success"] += s.PhoneKey==null ? " Thanh toán tại cổng." : " Có thể tra phí bằng SĐT và OTP.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Inspect(string licensePlate, int? expectedLotId = null)
    {
        var lotId=await StaffLot(expectedLotId);
        var plate=ParkingOperations.Plate(licensePlate);
        var s=await _context.ParkingSessions.AsNoTracking().Include(x=>x.ParkingLot)
            .SingleOrDefaultAsync(x=>x.ParkingLotId==lotId && x.LicensePlateNormalized==plate &&
                (x.Status==SessionStatuses.Parking || x.Status==SessionStatuses.Paid))
            ?? throw new ParkingRule("Không tìm thấy xe đang gửi ở bãi này.");
        var photo=await _context.GatePhotos.Where(p=>p.SessionId==s.Id).Select(p=>p.Jpeg).SingleOrDefaultAsync();
        var now=DateTime.Now;
        var due=_pricing.IsWithinExitWindow(s,s.ParkingLot!,now)?0:_pricing.CalculateRemainingDue(s,s.ParkingLot!,now);
        return Json(new {s.Id,plate,s.CheckInAt,due,photo});
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Collect(long sessionId,decimal expected,string method,int? expectedLotId=null,string? ocrPlate=null,string? reason=null,bool verified=false)
    {
        var lotId=await StaffLot(expectedLotId);
        if (!string.IsNullOrWhiteSpace(ocrPlate))
        {
            var plate=await _context.ParkingSessions.Where(s=>s.Id==sessionId && s.ParkingLotId==lotId)
                .Select(s=>s.LicensePlateNormalized).SingleOrDefaultAsync()
                ?? throw new ParkingRule("Không tìm thấy xe đang gửi ở bãi này.");
            ParkingOperations.CorrectionReason(plate,ocrPlate,reason,verified);
        }
        var amount=await _ops.Collect(lotId,sessionId,CurrentUserId,expected,method);
        TempData["Success"]=$"Đã ghi nhận {amount:N0}đ tại cổng. Đối chiếu xe trước khi xác nhận ra.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GateCheckOut(string licensePlate,string? ocrPlate,string? reason,long? inspectedId,int? expectedLotId=null,bool verified=false,Guid? requestId=null,int? confidence=null)
    {
        if(!inspectedId.HasValue) throw new ParkingRule("Hãy kiểm tra xe trước khi cho ra.");
        var s=await _ops.Exit(await StaffLot(expectedLotId),licensePlate,
            new(CurrentUserId,ocrPlate,reason,requestId,confidence,verified),inspectedId:inspectedId);
        TempData["Success"]=$"Xe {s.LicensePlateNormalized} · {s.VehicleCode} đã ra. Đã trả chỗ.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignSlot(long sessionId, long slotId, int? expectedLotId = null)
    {
        var lotId = await StaffLot(expectedLotId);
        await _ops.Write(async () =>
        {
            var lot = await _ops.Lot(lotId);
            var session = lot.Sessions.SingleOrDefault(s => s.Id == sessionId);
            var slot = Availability.For(lot, DateTime.UtcNow).Candidates.SingleOrDefault(c => c.Id == slotId);
            if (!lot.UsesMap || session == null || slot == null)
                throw new ParkingRule("Lượt gửi hoặc ô đỗ không còn phù hợp. Vui lòng chọn lại.");
            session.SlotId = slot.Id;
            session.UpdatedAt = DateTime.Now;
            return true;
        });
        TempData["Success"] = "Đã cập nhật vị trí xe.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCadSlotStatus(long cellId, int? expectedLotId = null)
    {
        var lotId=await StaffLot(expectedLotId);
        await _ops.Write(async () =>
        {
            var lot=await _ops.Lot(lotId);
            var cell=lot.MapCells.SingleOrDefault(c=>c.Id==cellId && c.CellType==MapCellTypes.Slot);
            if(!lot.UsesMap || cell==null || cell.Status==SlotStatuses.Maintenance || lot.Sessions.Any(s=>s.SlotId==cellId))
                throw new ParkingRule("Ô đang bảo trì, đã gán cho xe hoặc không hợp lệ.");
            if(cell.Status==SlotStatuses.Available && Availability.For(lot,DateTime.UtcNow).Free<1)
                throw new ParkingRule("Cần đối chiếu các suất đang giữ.");
            cell.Status=cell.Status==SlotStatuses.Occupied ? SlotStatuses.Available : SlotStatuses.Occupied;
            return true;
        });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConnectCamera(int deviceId, string? streamUrl, string status, string? returnTo = null)
    {
        var staff = await GetCurrentStaffAsync();
        if (staff?.ParkingLotId == null) return RedirectToAction(nameof(Index));

        var device = await _context.ParkingDevices
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.ParkingLotId == staff.ParkingLotId.Value && d.DeviceType == DeviceTypes.CameraAnpr);

        if (device == null) return NotFound();

        device.StreamUrl = string.IsNullOrWhiteSpace(streamUrl) ? null : streamUrl.Trim();
        device.Status = string.IsNullOrWhiteSpace(status) ? DeviceStatuses.Online : status;
        device.LastCheckedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        TempData["Success"] = string.IsNullOrEmpty(device.StreamUrl)
            ? $"Đã chuyển '{device.Name}' về chế độ mô phỏng ANPR ({DisplayText.Label(device.Status)})."
            : $"Đã lưu kết nối luồng camera '{device.Name}' ({device.StreamUrl}).";

        return returnTo == "Cameras" ? RedirectToAction(nameof(Cameras)) : RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Cameras(string? zone = null)
    {
        var staff = await _context.Users
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.Devices)
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.MapCells)
            .FirstOrDefaultAsync(u => u.Id == CurrentUserId && u.IsActive);

        if (staff?.AssignedParkingLot == null)
        {
            return View("NoAssignedLot");
        }

        var lot = staff.AssignedParkingLot;
        var allCameras = lot.Devices
            .Where(d => d.DeviceType == DeviceTypes.CameraAnpr)
            .OrderBy(d => d.Id)
            .ToList();

        if (zone == "gate")
        {
            allCameras = allCameras
                .Where(c => c.Location.Contains("VÀO", StringComparison.OrdinalIgnoreCase) ||
                            c.Location.Contains("RA", StringComparison.OrdinalIgnoreCase) ||
                            c.Location.Contains("Cổng", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        else if (zone == "indoor")
        {
            allCameras = allCameras
                .Where(c => !c.Location.Contains("Cổng", StringComparison.OrdinalIgnoreCase) &&
                            !c.Location.Contains("VÀO", StringComparison.OrdinalIgnoreCase) &&
                            !c.Location.Contains("RA", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var recentSessions = await _context.ParkingSessions
            .Where(s => s.ParkingLotId == lot.Id)
            .OrderByDescending(s => s.UpdatedAt)
            .Take(12)
            .ToListAsync();

        ViewBag.Lot = lot;
        ViewBag.ZoneFilter = zone;
        ViewBag.Cameras = allCameras;
        ViewBag.OtherDevices = lot.Devices.Where(d => d.DeviceType != DeviceTypes.CameraAnpr).OrderBy(d => d.Id).ToList();
        ViewBag.RecentSessions = recentSessions;

        return View();
    }
}
