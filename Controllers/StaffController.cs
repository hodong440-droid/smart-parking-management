using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
    private readonly AnprClient _anpr;
    private readonly SlotMonitoringService _slotMonitor;

    public StaffController(AppDbContext context, PricingService pricing, ParkingOperations ops, AnprClient anpr, SlotMonitoringService slotMonitor)
    {
        _context = context;
        _pricing = pricing;
        _ops = ops;
        _anpr = anpr;
        _slotMonitor = slotMonitor;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task<User?> GetCurrentStaffAsync()
    {
        return await _context.Users
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.MapCells)
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.Devices).ThenInclude(d=>d.Gate)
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
            .Include(s => s.Slot)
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
            .Where(d => d.DeviceType == DeviceTypes.CameraAnpr && (lot.AiSlotMonitoringEnabled || d.Gate != null))
            .OrderBy(d => d.Id)
            .ToList();
        ViewBag.AnprEnabled = _anpr.Enabled;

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

    [HttpGet]
    public async Task<IActionResult> AutoGate([FromServices] IWebHostEnvironment env)
    {
        if(!env.IsDevelopment()) return NotFound();
        var staff=await GetCurrentStaffAsync();
        if(staff?.AssignedParkingLot==null) return View("NoAssignedLot");
        var lot=await _ops.Lot(staff.AssignedParkingLot.Id);
        if(lot.UsesMap||lot.AiSlotMonitoringEnabled) return RedirectToAction(nameof(Index));
        ViewBag.Lot=lot;
        ViewBag.Capacity=Availability.For(lot,DateTime.UtcNow);
        ViewBag.Cameras=staff.AssignedParkingLot.Devices.Where(d=>d.DeviceType==DeviceTypes.CameraAnpr&&d.Gate!=null)
            .OrderBy(d=>d.Gate!.Direction).ThenBy(d=>d.Id).ToList();
        ViewBag.AnprEnabled=_anpr.Enabled;
        return View();
    }

    private const long MaxGateBatch=9*1024*1024;

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("AnprRead")]
    [SlotBatchUploadLimit(MaxGateBatch), RequestSizeLimit(MaxGateBatch), RequestFormLimits(MultipartBodyLengthLimit=MaxGateBatch)]
    public async Task<IActionResult> AutoGateScan(int deviceId, Guid requestId, List<IFormFile>? frames, int expectedLotId, string? phone, [FromServices] IWebHostEnvironment env, CancellationToken ct)
    {
        if(!env.IsDevelopment()) return NotFound();
        var lotId=await StaffLot(expectedLotId);
        var camera=await _context.ParkingDevices.AsNoTracking().Include(d=>d.Gate).SingleOrDefaultAsync(d=>d.Id==deviceId&&d.ParkingLotId==lotId&&d.DeviceType==DeviceTypes.CameraAnpr,ct);
        if(camera?.Gate==null||camera.Status!=DeviceStatuses.Online||camera.Gate.Direction is not ("IN" or "OUT"))
            return BadRequest(new {message="Camera cổng không hợp lệ, khác bãi hoặc đang ngoại tuyến."});
        if(requestId==Guid.Empty||frames?.Count!=2)
            return BadRequest(new {message="Cần hai khung hình khác nhau của cùng xe."});
        var images=new List<byte[]>(2);
        foreach(var file in frames)
        {
            if(file.Length<=0||file.Length>_anpr.MaxUploadBytes) return BadRequest(new {message="Khung ảnh không hợp lệ hoặc vượt giới hạn."});
            using var ms=new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms,ct);
            var bytes=ms.ToArray();
            if(AnprClient.DetectImageMediaType(bytes)==null) return BadRequest(new {message="Chỉ nhận ảnh JPEG/PNG/WebP."});
            images.Add(bytes);
        }
        if(images[0].AsSpan().SequenceEqual(images[1]))
            return BadRequest(new {message="Hai khung giống hệt nhau. Chọn hai thời điểm khác nhau hoặc đối chiếu thủ công."});
        var readings=new List<AnprRecognitionDto>(2);
        foreach(var bytes in images)
        {
            var result=await _anpr.RecognizeAsync(bytes,ct);
            if(!result.Available||result.Data is not {Status:"ok",Confidence:>=85} data||data.Boxes.Count!=1)
                return BadRequest(new {message="Không đọc được một biển ô tô đủ tin cậy (hai khung, ≥85/100). Hãy đối chiếu thủ công."});
            readings.Add(data);
        }
        if(readings[0].Plate!=readings[1].Plate)
            return BadRequest(new {message="Hai khung không trùng biển số. Không mở barie."});
        try
        {
            var outcome=await _ops.AutomaticGate(lotId,CurrentUserId,deviceId,readings[0].Plate,readings.Min(r=>r.Confidence!.Value),requestId,phone);
            return Json(outcome);
        }
        catch(ParkingRule e) { return BadRequest(new {message=e.Message}); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AutoGateCollect(long sessionId, decimal expected, string method, int expectedLotId, [FromServices] IWebHostEnvironment env)
    {
        if(!env.IsDevelopment()) return NotFound();
        var lotId=await StaffLot(expectedLotId);
        try { var amount=await _ops.Collect(lotId,sessionId,CurrentUserId,expected,method); return Json(new {amount}); }
        catch(ParkingRule e){return BadRequest(new {message=e.Message});}
    }

    [HttpPost, RawImageStreamOnly, ValidateAntiForgeryToken, EnableRateLimiting("AnprRead")]
    [RequestSizeLimit(4_194_304)]
    public async Task<IActionResult> RecognizePlate([FromQuery] int? expectedLotId = null)
    {
        await StaffLot(expectedLotId);
        if (!_anpr.Enabled)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { fallback = true, message = "Dịch vụ ANPR nâng cao đang tắt." });

        var rawContentType = Request.ContentType ?? "";
        var mediaType = rawContentType.Split(';', 2)[0].Trim().ToLowerInvariant();
        if (mediaType is not ("image/png" or "image/jpeg" or "image/webp"))
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { fallback = false, message = "Chỉ chấp nhận luồng byte ảnh PNG, JPEG hoặc WebP; không dùng multipart." });

        if (Request.ContentLength is long declaredLength)
        {
            if (declaredLength <= 0)
                return BadRequest(new { fallback = false, message = "Chưa có khung hình gửi nhận diện." });
            if (declaredLength > _anpr.MaxUploadBytes)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, new { fallback = false, message = $"Ảnh vượt giới hạn {_anpr.MaxUploadBytes / (1024 * 1024)} MB." });
        }

        byte[] bytes;
        var initialCap = Request.ContentLength is long cl && cl > 0 ? (int)Math.Min(cl, _anpr.MaxUploadBytes) : 65536;
        using (var ms = new MemoryStream(initialCap))
        {
            var buffer = new byte[32768];
            int read;
            while ((read = await Request.Body.ReadAsync(buffer, HttpContext.RequestAborted)) > 0)
            {
                if (ms.Length + read > _anpr.MaxUploadBytes)
                    return StatusCode(StatusCodes.Status413PayloadTooLarge, new { fallback = false, message = $"Ảnh vượt giới hạn {_anpr.MaxUploadBytes / (1024 * 1024)} MB." });
                ms.Write(buffer, 0, read);
            }
            bytes = ms.ToArray();
        }

        if (bytes.Length == 0)
            return BadRequest(new { fallback = false, message = "Chưa có khung hình gửi nhận diện." });

        if (AnprClient.DetectImageMediaType(bytes) == null)
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { fallback = false, message = "Dữ liệu ảnh PNG, JPEG hoặc WebP không hợp lệ." });

        var result = await _anpr.RecognizeAsync(bytes, HttpContext.RequestAborted);
        if (!result.Available)
        {
            var isFallback = result.HttpStatus >= 500;
            return StatusCode(result.HttpStatus, new { fallback = isFallback, message = result.ErrorMessage });
        }

        return Json(result.Data);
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

        var device = await _context.ParkingDevices.Include(d=>d.Gate)
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.ParkingLotId == staff.ParkingLotId.Value && d.DeviceType == DeviceTypes.CameraAnpr &&
                (staff.AssignedParkingLot!.AiSlotMonitoringEnabled || d.Gate != null));

        if (device == null) return NotFound();

        var url = string.IsNullOrWhiteSpace(streamUrl) ? null : streamUrl.Trim();
        if (url != null && (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) || url.Length > 500))
        {
            TempData["Error"] = "Địa chỉ luồng camera chỉ chấp nhận http:// hoặc https:// (tối đa 500 ký tự), hoặc để trống.";
            return returnTo == "Cameras" ? RedirectToAction(nameof(Cameras)) : RedirectToAction(nameof(Index));
        }

        var nextStatus = string.IsNullOrWhiteSpace(status) ? DeviceStatuses.Online : status.Trim().ToUpperInvariant();
        if (nextStatus is not (DeviceStatuses.Online or DeviceStatuses.Offline or DeviceStatuses.Maintenance))
        {
            TempData["Error"] = "Trạng thái thiết bị không hợp lệ.";
            return returnTo == "Cameras" ? RedirectToAction(nameof(Cameras)) : RedirectToAction(nameof(Index));
        }

        device.StreamUrl = url;
        device.Status = nextStatus;
        device.LastCheckedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        TempData["Success"] = string.IsNullOrEmpty(device.StreamUrl)
            ? $"Đã ngắt nguồn IP của {device.Name}."
            : $"Đã lưu cấu hình mô phỏng cho camera '{device.Name}'.";

        return returnTo == "Cameras" ? RedirectToAction(nameof(Cameras)) : RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Cameras(string? zone = null)
    {
        var staff = await _context.Users
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.Devices).ThenInclude(d=>d.Gate)
            .Include(u => u.AssignedParkingLot)
                .ThenInclude(p => p!.MapCells)
            .FirstOrDefaultAsync(u => u.Id == CurrentUserId && u.IsActive);

        if (staff?.AssignedParkingLot == null)
        {
            return View("NoAssignedLot");
        }

        var lot = staff.AssignedParkingLot;
        var allCameras = lot.Devices
            .Where(d => d.DeviceType == DeviceTypes.CameraAnpr && (lot.AiSlotMonitoringEnabled || d.Gate != null))
            .OrderBy(d => d.Id)
            .ToList();

        if (zone == "gate")
        {
            allCameras = allCameras.Where(c => c.Gate != null).ToList();
        }
        else if (zone == "indoor")
        {
            allCameras = allCameras.Where(c => c.Gate == null).ToList();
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

    [HttpGet]
    public async Task<IActionResult> SlotMonitor()
    {
        var staff = await GetCurrentStaffAsync();
        if (staff?.AssignedParkingLot == null)
            return View("NoAssignedLot");

        var utc = DateTime.UtcNow;
        var lot = await _ops.Lot(staff.AssignedParkingLot.Id);
        if (!lot.UsesMap || !lot.AiSlotMonitoringEnabled) return RedirectToAction(nameof(Index));
        var state = Availability.For(lot, utc);

        var activeSessions = await _context.ParkingSessions.AsNoTracking()
            .Include(s => s.Slot)
            .Where(s => s.ParkingLotId == lot.Id &&
                (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid))
            .OrderByDescending(s => s.CheckInAt)
            .ToListAsync();

        var cameras = lot.Devices
            .Where(d => d.DeviceType == DeviceTypes.CameraAnpr)
            .OrderBy(d => d.Id)
            .ToList();

        var rois = await _context.SlotCameraRois.AsNoTracking()
            .Include(r => r.Device)
            .Include(r => r.Slot)
            .Where(r => r.ParkingLotId == lot.Id && r.IsActive)
            .OrderBy(r => r.Slot!.SlotCode)
            .ToListAsync();

        var observations = await _context.SlotObservations.AsNoTracking()
            .Include(o => o.Slot)
            .Include(o => o.Device)
            .Include(o => o.Session)
            .Where(o => o.ParkingLotId == lot.Id)
            .OrderByDescending(o => o.ObservedUtc)
            .ThenByDescending(o => o.Id)
            .Take(40)
            .ToListAsync();

        var assignableSlots = lot.MapCells
            .Where(c => c.CellType == MapCellTypes.Slot && c.Status != SlotStatuses.Maintenance)
            .OrderBy(c => c.SlotCode)
            .ToList();

        ViewBag.Lot = lot;
        ViewBag.Capacity = state;
        ViewBag.ActiveSessions = activeSessions;
        ViewBag.Cameras = cameras;
        ViewBag.Rois = rois;
        ViewBag.Observations = observations;
        ViewBag.AssignableSlots = assignableSlots;
        ViewBag.AnprEnabled = _anpr.Enabled;
        return View();
    }

    private const long MaxSlotBatchTotalBytes = 10 * 1024 * 1024;

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AnprRead")]
    [SlotBatchUploadLimit(MaxSlotBatchTotalBytes)]
    [RequestSizeLimit(MaxSlotBatchTotalBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxSlotBatchTotalBytes)]
    public async Task<IActionResult> ProcessSlotFrames(int deviceId, List<IFormFile>? frames, CancellationToken cancellationToken = default)
    {
        var staff = await GetCurrentStaffAsync();
        if (staff?.AssignedParkingLot == null)
            return View("NoAssignedLot");

        var lot = staff.AssignedParkingLot;
        if (!lot.UsesMap || !lot.AiSlotMonitoringEnabled)
        {
            TempData["Error"] = "Bãi đỗ chưa bật giám sát ô bằng camera AI.";
            return RedirectToAction(nameof(SlotMonitor));
        }

        var camera = lot.Devices.SingleOrDefault(d => d.Id == deviceId && d.DeviceType == DeviceTypes.CameraAnpr);
        if (camera == null || camera.Status != DeviceStatuses.Online)
        {
            TempData["Error"] = "Camera không thuộc bãi đỗ hoặc đang ngoại tuyến.";
            return RedirectToAction(nameof(SlotMonitor));
        }

        var rois = await _context.SlotCameraRois.AsNoTracking()
            .Include(r => r.Slot)
            .Where(r => r.ParkingLotId == lot.Id && r.DeviceId == camera.Id && r.IsActive && r.Slot != null)
            .OrderBy(r => r.Slot!.SlotCode)
            .ToListAsync(cancellationToken);

        if (rois.Count == 0)
        {
            TempData["Error"] = "Camera này chưa có vùng ROI ô đỗ nào được cấu hình.";
            return RedirectToAction(nameof(SlotMonitor));
        }

        if (frames == null || frames.Count < SlotMonitoringService.DefaultMinStableFrames || frames.Count > 10)
        {
            TempData["Error"] = $"Vui lòng chọn từ {SlotMonitoringService.DefaultMinStableFrames} đến 10 khung hình (PNG/JPEG/WebP).";
            return RedirectToAction(nameof(SlotMonitor));
        }

        // Snapshot receive time BEFORE inference (replay upload, NOT live camera clock)
        var capturedUtc = DateTime.UtcNow;
        long totalBytes = 0;
        var base64Frames = new List<string>(frames.Count);
        using var batchHasher = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        batchHasher.AppendData(System.Text.Encoding.UTF8.GetBytes($"{lot.Id}:{camera.Id}:"));

        foreach (var file in frames)
        {
            totalBytes += file.Length;
            if (file.Length <= 0 || file.Length > _anpr.MaxUploadBytes || totalBytes > MaxSlotBatchTotalBytes)
            {
                TempData["Error"] = "Tổng dung lượng khung hình vượt giới hạn an toàn (10 MB) hoặc tệp trống.";
                return RedirectToAction(nameof(SlotMonitor));
            }
            using var ms = new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms, cancellationToken);
            var bytes = ms.ToArray();
            if (AnprClient.DetectImageMediaType(bytes) == null)
            {
                TempData["Error"] = "Chỉ chấp nhận tệp ảnh PNG, JPEG hoặc WebP hợp lệ.";
                return RedirectToAction(nameof(SlotMonitor));
            }
            batchHasher.AppendData(bytes);
            base64Frames.Add(Convert.ToBase64String(bytes));
        }

        var batchHash = Convert.ToHexString(batchHasher.GetHashAndReset());
        var roiInputs = rois.Select(r => new AnprClient.SlotRoiInput(r.SlotId, r.Slot!.SlotCode ?? "", r.X, r.Y, r.Width, r.Height)).ToList();

        // Server-enforced policy: never allow clients to lower min_stable_frames below 3
        var (ok, err, aiResult) = await _anpr.ConfirmSlotsAsync(
            base64Frames,
            roiInputs,
            SlotMonitoringService.DefaultMinStableFrames,
            SlotMonitoringService.DefaultMinConfidence,
            cancellationToken);

        if (!ok || aiResult == null)
        {
            TempData["Error"] = err ?? "Không gọi được dịch vụ nhận diện ô AI. Cổng vào/ra vẫn hoạt động bình thường.";
            return RedirectToAction(nameof(SlotMonitor));
        }

        var batchInputs = aiResult.Slots.Select(item => new SlotObservationInput(
            item.SlotId,
            item.SlotCode,
            item.Status,
            string.IsNullOrWhiteSpace(item.Plate) ? null : item.Plate,
            item.Confidence,
            item.StableFrames,
            $"status={item.Status}, frames={item.FramesChecked}")).ToList();

        List<SlotObservationOutcome> outcomes;
        try
        {
            outcomes = await _slotMonitor.ConfirmBatchAsync(
                lot.Id,
                camera.Id,
                batchHash,
                capturedUtc,
                batchInputs,
                $"mode=upload_replay, engine={aiResult.Engine}",
                SlotMonitoringService.DefaultMinConfidence);
        }
        catch (ParkingRule rule)
        {
            TempData["Error"] = rule.Message;
            return RedirectToAction(nameof(SlotMonitor));
        }

        var confirmed = outcomes.Count(o => o.Assigned);
        var conflicts = outcomes.Count(o => o.Status == SlotObservationStatuses.IgnoredConflict);
        var duplicates = outcomes.Count(o => o.Status == SlotObservationStatuses.IgnoredDuplicate);
        var pending = outcomes.Count - confirmed - conflicts - duplicates;
        var details = outcomes.Select(o => $"{o.SlotCode}: {o.Message}").ToList();

        TempData["Success"] = $"[Upload đối chiếu · {aiResult.Engine} · {aiResult.LatencyMs:0} ms] {aiResult.FramesCount} khung hình: gán {confirmed}, chờ xác minh {pending}, xung đột {conflicts}, trùng lặp {duplicates}."
            + (details.Count > 0 ? " " + string.Join(" | ", details) : "");
        return RedirectToAction(nameof(SlotMonitor));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveSlotObservation(long observationId, string actionType, long? targetSlotId, long? sessionId, string? reason)
    {
        var staff = await GetCurrentStaffAsync();
        if (staff?.AssignedParkingLot == null)
            return View("NoAssignedLot");

        try
        {
            var outcome = await _slotMonitor.ResolveObservationAsync(
                staff.AssignedParkingLot.Id,
                observationId,
                staff.Id,
                actionType,
                targetSlotId,
                sessionId,
                reason);
            TempData["Success"] = outcome.Message;
        }
        catch (ParkingRule rule)
        {
            TempData["Error"] = rule.Message;
        }

        return RedirectToAction(nameof(SlotMonitor));
    }
}
