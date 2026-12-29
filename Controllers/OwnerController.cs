using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Owner)]
public class OwnerController : Controller
{
    private readonly AppDbContext _context;
    private readonly ParkingOperations _ops;
    private readonly ReportingService _reports;
    private readonly RenewalQuotes _quotes;

    public OwnerController(AppDbContext context, ParkingOperations ops, ReportingService reports, RenewalQuotes quotes)
    {
        _context = context;
        _ops = ops;
        _reports = reports;
        _quotes = quotes;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Occupancy([FromServices] OccupancyReport report, int? lotId,
        DateOnly? date, CancellationToken ct)
    {
        var now = PlanExpiry.Now;
        var day = date?.ToDateTime(TimeOnly.MinValue) ?? now.Date;
        if (!ModelState.IsValid || day > now.Date || day < new DateTime(1753, 1, 1)) return BadRequest();
        var model = await report.GetAsync(DashboardLots.For(_context, User), lotId, day, now, ct);
        return model == null ? NotFound() : View(model);
    }

    public record HoldReview(long Id, Guid Version, int LotId, string LotName,
        string Plate, string Status, long? SessionId, string? Reason);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewArrival(int lotId, long incidentId, Guid version,
        string resolution, string? conclusion)
    {
        if (resolution is not (IncidentResolutions.ConfirmEntered or IncidentResolutions.ConfirmNotEntered or IncidentResolutions.Reconciled))
            throw new ParkingRule("Vui lòng chọn kết quả đối chiếu.");
        TempData["Success"] = await _ops.ResolveIncident(lotId, incidentId, version, resolution,
            conclusion, CurrentUserId, asOwner: true);
        return RedirectToAction(nameof(Index), new { lotId });
    }

    // 1. TỔNG QUAN & DOANH THU
    [HttpGet]
    public async Task<IActionResult> Index(int? lotId = null)
    {
        var lots = await _context.ParkingLots.AsNoTracking()
            .Where(p => p.OwnerId == CurrentUserId)
            .WithCapacity()
            .OrderBy(p => p.Id)
            .ToListAsync();

        var authorizedIds = lots.Select(l => l.Id).ToHashSet();
        if (lotId.HasValue && !authorizedIds.Contains(lotId.Value))
            throw new ParkingRule("Bạn không sở hữu bãi đỗ được yêu cầu.");

        var scopedLots = lotId.HasValue ? lots.Where(l => l.Id == lotId.Value).ToList() : lots;
        var lotIds = scopedLots.Select(l => l.Id).ToList();

        ViewBag.UnstaffedNames = await _context.ParkingLots.Where(l => lotIds.Contains(l.Id)).UnstaffedNamesAsync(_context.Users);
        ViewBag.HoldReviews = await (
            from incident in _context.Incidents.AsNoTracking()
            join hold in _context.Reservations on incident.TargetId equals hold.Id
            where lotIds.Contains(incident.ParkingLotId) && incident.ParkingLotId == hold.ParkingLotId
                && incident.TargetType == "Reservation" && incident.Kind == IncidentKinds.ArrivedOverdue
                && incident.Status == IncidentStatuses.InProgress && incident.Resolution == IncidentResolutions.EscalateOwner
            orderby incident.CreatedUtc
            select new HoldReview(incident.Id, incident.Version, hold.ParkingLotId, hold.ParkingLot.Name,
                hold.Plate, hold.Status, hold.SessionId, incident.Conclusion)).ToListAsync();

        var now = DateTime.Now;
        var today = now.Date;
        var start = today.AddDays(-6);
        var tomorrow = today.AddDays(1);
        var sessions = _context.ParkingSessions.AsNoTracking().Where(s => lotIds.Contains(s.ParkingLotId));
        var total = await sessions.CountAsync();
        var daily = await sessions.Where(s => s.CheckInAt >= start && s.CheckInAt < tomorrow)
            .GroupBy(s => s.CheckInAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Day, x => x.Count);
        // WithCapacity already loaded the two active statuses for occupancy.
        var active = scopedLots.SelectMany(l => l.Sessions);
        var parking = active.Count(s => s.Status == SessionStatuses.Parking);
        var paid = active.Count(s => s.Status == SessionStatuses.Paid);
        var rev = await _reports.GetParkingRevenueAsync(lotIds, now);

        ViewBag.SelectedLotId = lotId;
        ViewBag.TodayRevenue = rev.TodayRevenue;
        ViewBag.MonthRevenue = rev.MonthRevenue;
        ViewBag.TotalSessions = total;
        ViewBag.ParkingOnlyCount = parking;
        ViewBag.PaidWaitingCount = paid;
        ViewBag.ActiveCars = parking + paid;

        ViewBag.MorningRev = rev.MorningRevenue;
        ViewBag.AfternoonRev = rev.AfternoonRevenue;
        ViewBag.NightRev = rev.NightRevenue;

        var last7Days = Enumerable.Range(0, 7).Select(i => today.AddDays(-6 + i)).ToList();
        ViewBag.ChartLabels = rev.ChartLabels;
        ViewBag.ChartValues = rev.ChartValues;
        ViewBag.ChartCounts = last7Days.Select(d => daily.GetValueOrDefault(d)).ToList();

        // Trạng thái lấp đầy từng bãi
        ViewBag.Capacities = lots.ToDictionary(l => l.Id, l => Availability.For(l, DateTime.UtcNow));
        return View(lots);
    }

    // 2. BÃI ĐỖ & HẠ TẦNG (Khu vực, Slot, Bảng giá, Thiết bị/Cảm biến)
    [HttpGet]
    public async Task<IActionResult> Infrastructure(int? lotId = null)
    {
        var lots = await _context.ParkingLots.AsNoTracking()
            .Where(p => p.OwnerId == CurrentUserId)
            .OrderBy(p => p.Id)
            .ToListAsync();

        var selectedLot = lotId.HasValue
            ? lots.FirstOrDefault(l => l.Id == lotId.Value)
            : lots.FirstOrDefault();

        if (selectedLot != null)
        {
            // Only the selected lot displays its map, assignments and devices.
            selectedLot = await _context.ParkingLots.AsNoTracking().AsSplitQuery()
                .Include(p => p.MapCells)
                .Include(p => p.Devices).ThenInclude(d => d.Gate)
                .Include(p => p.Sessions.Where(s => s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid))
                .SingleOrDefaultAsync(p => p.OwnerId == CurrentUserId && p.Id == selectedLot.Id);
            if(selectedLot?.AiSlotMonitoringEnabled == true){
                ViewBag.RoiCount = await _context.SlotCameraRois.CountAsync(r => r.ParkingLotId == selectedLot.Id && r.IsActive);
                ViewBag.ObservationCount = await _context.SlotObservations.CountAsync(r => r.ParkingLotId == selectedLot.Id);
                ViewBag.AssignedStaffCount = await _context.Users.CountAsync(u => u.Role == UserRoles.Staff && u.IsActive && u.ParkingLotId == selectedLot.Id);
            }
        }
        ViewBag.SelectedLot = selectedLot;
        return View(lots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSlotMaintenance(long cellId, int lotId)
    {
        await _ops.Write(async () =>
        {
            var lot=await _ops.Lot(lotId);
            var cell=lot.MapCells.SingleOrDefault(c=>c.Id==cellId && c.CellType==MapCellTypes.Slot);
            if(!lot.UsesMap || lot.OwnerId!=CurrentUserId || cell==null || cell.Status==SlotStatuses.Occupied ||
                lot.Sessions.Any(s=>s.SlotId==cellId)) throw new ParkingRule("Không thể bảo trì ô này.");
            if(cell.Status==SlotStatuses.Available && Availability.For(lot,DateTime.UtcNow).Free<1)
                throw new ParkingRule("Cần bảo đảm đủ chỗ cho xe đã đặt.");
            cell.Status=cell.Status==SlotStatuses.Maintenance ? SlotStatuses.Available : SlotStatuses.Maintenance;
            return true;
        });
        return RedirectToAction(nameof(Infrastructure), new { lotId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDevice(int parkingLotId, string name, string deviceType, string location, string? gateDirection = null)
    {
        var lot = await _context.ParkingLots
            .Include(p => p.ServicePackage)
            .Include(p => p.Devices).ThenInclude(d=>d.Gate)
            .FirstOrDefaultAsync(p => p.Id == parkingLotId && p.OwnerId == CurrentUserId);
        if (lot == null) return NotFound();

        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120 ||
            deviceType is not (DeviceTypes.CameraAnpr or DeviceTypes.Barrier or DeviceTypes.Sensor))
        {
            TempData["Error"] = "Kiểm tra tên thiết bị (1–120 ký tự) và loại thiết bị hợp lệ.";
            return RedirectToAction(nameof(Infrastructure), new { lotId = parkingLotId });
        }

        var dir = (gateDirection ?? string.Empty).Trim().ToUpperInvariant();
        if (dir == "NONE") dir = string.Empty;
        if (!lot.UsesMap && (deviceType!=DeviceTypes.CameraAnpr || dir is not ("IN" or "OUT")))
        {
            TempData["Error"]="Bãi quản lý theo lượt chỉ sử dụng camera cổng IN/OUT.";
            return RedirectToAction(nameof(Infrastructure),new {lotId=parkingLotId});
        }
        if (deviceType == DeviceTypes.CameraAnpr && dir.Length > 0 && dir is not ("IN" or "OUT"))
        {
            TempData["Error"] = "Hướng cổng camera chỉ nhận IN, OUT hoặc Không gắn cổng.";
            return RedirectToAction(nameof(Infrastructure), new { lotId = parkingLotId });
        }

        if (lot.ServicePackage != null)
        {
            if (deviceType == DeviceTypes.Barrier && !lot.ServicePackage.AllowAutoBarrier)
            {
                TempData["Error"] = $"Gói '{lot.ServicePackage.PackageName}' chưa hỗ trợ kết nối Barie tự động. Vui lòng nâng cấp lên Gói Tiêu chuẩn (Pro) trở lên!";
                return RedirectToAction(nameof(Infrastructure), new { lotId = parkingLotId });
            }
            if (deviceType == DeviceTypes.Sensor && !lot.ServicePackage.AllowSlotSensor)
            {
                TempData["Error"] = $"Gói '{lot.ServicePackage.PackageName}' chưa hỗ trợ API Cảm biến từng ô đỗ. Vui lòng nâng cấp lên Gói Tiêu chuẩn (Pro) trở lên!";
                return RedirectToAction(nameof(Infrastructure), new { lotId = parkingLotId });
            }
            if (deviceType == DeviceTypes.CameraAnpr && lot.ServicePackage.MaxLanes.HasValue)
            {
                var currentLanes = lot.Devices.Count(d => d.DeviceType == DeviceTypes.CameraAnpr && (lot.UsesMap || d.Gate!=null));
                if (currentLanes >= lot.ServicePackage.MaxLanes.Value)
                {
                    TempData["Error"] = $"Gói '{lot.ServicePackage.PackageName}' giới hạn tối đa {lot.ServicePackage.MaxLanes} làn Camera vào/ra.";
                    return RedirectToAction(nameof(Infrastructure), new { lotId = parkingLotId });
                }
            }
        }

        GateCamera? gate = null;
        if (deviceType == DeviceTypes.CameraAnpr && dir is "IN" or "OUT")
        {
            var baseCode = $"VINH-{lot.Id:00}-{dir}";
            var existingCodes = (await _context.GateCameras.AsNoTracking()
                .Where(g => g.GateCode.StartsWith(baseCode))
                .Select(g => g.GateCode)
                .ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var gateCode = baseCode;
            var seq = 2;
            while (existingCodes.Contains(gateCode))
            {
                gateCode = $"{baseCode}-{seq:00}";
                seq++;
            }
            gate = new GateCamera { GateCode = gateCode, Direction = dir };
        }

        var defaultLoc = gate?.Direction == "OUT" ? "Cổng RA" : "Cổng VÀO";
        _context.ParkingDevices.Add(new ParkingDevice
        {
            ParkingLotId = parkingLotId,
            Name = name.Trim(),
            DeviceType = deviceType,
            Location = string.IsNullOrWhiteSpace(location) ? defaultLoc : location.Trim(),
            Status = DeviceStatuses.Online,
            LastCheckedAt = DateTime.Now,
            Gate = gate
        });
        await _context.SaveChangesAsync();

        var gateNote = gate != null ? $" (Mã cổng: {gate.GateCode} · {gate.Direction})" : string.Empty;
        TempData["Success"] = $"Đã thêm thiết bị '{name.Trim()}'{gateNote} vào {lot.Name}.";
        return RedirectToAction(nameof(Infrastructure), new { lotId = parkingLotId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleDeviceStatus(int deviceId, int lotId)
    {
        var device = await _context.ParkingDevices
            .Include(d => d.ParkingLot).Include(d=>d.Gate)
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.ParkingLot!.OwnerId == CurrentUserId &&
                (d.ParkingLot.UsesMap || d.Gate!=null));

        if (device == null) return NotFound();

        device.Status = device.Status == DeviceStatuses.Online ? DeviceStatuses.Maintenance : DeviceStatuses.Online;
        device.LastCheckedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Thiết bị '{device.Name}' -> {DisplayText.Label(device.Status)}.";
        return RedirectToAction(nameof(Infrastructure), new { lotId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDevice(int deviceId, int lotId)
    {
        var device = await _context.ParkingDevices
            .Include(d => d.ParkingLot).Include(d=>d.Gate)
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.ParkingLot!.OwnerId == CurrentUserId &&
                (d.ParkingLot.UsesMap || d.Gate!=null));

        if (device == null) return NotFound();
        _context.ParkingDevices.Remove(device);
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Đã xóa thiết bị '{device.Name}'.";
        return RedirectToAction(nameof(Infrastructure), new { lotId });
    }

    // 3. NHÂN SỰ, CA TRỰC & NHẬT KÝ HOẠT ĐỘNG
    [HttpGet]
    public async Task<IActionResult> Staff()
    {
        var lots = await _context.ParkingLots
            .Where(p => p.OwnerId == CurrentUserId)
            .ToListAsync();
        var lotIds = lots.Select(l => l.Id).ToList();

        var staffMembers = await _context.Users
            .Where(u => u.Role == UserRoles.Staff && u.ParkingLotId.HasValue && lotIds.Contains(u.ParkingLotId.Value))
            .Include(u => u.AssignedParkingLot)
            .OrderBy(u => u.ParkingLotId)
            .ToListAsync();

        var activityLogs = await _context.ParkingSessions
            .Include(s => s.ParkingLot)
            .Where(s => lotIds.Contains(s.ParkingLotId) && (!string.IsNullOrWhiteSpace(s.Note) || s.Status == SessionStatuses.Expired))
            .OrderByDescending(s => s.UpdatedAt)
            .Take(30)
            .ToListAsync();

        ViewBag.Lots = lots;
        ViewBag.ActivityLogs = activityLogs;
        return View(staffMembers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStaff(string fullName, string email, string phone, string password, int parkingLotId, string shift)
    {
        var lot = await _context.ParkingLots
            .Include(p => p.ServicePackage)
            .Include(p => p.StaffMembers)
            .FirstOrDefaultAsync(p => p.Id == parkingLotId && p.OwnerId == CurrentUserId);
        if (lot == null) return NotFound();

        if (lot.ServicePackage?.MaxStaff.HasValue == true && lot.StaffMembers.Count >= lot.ServicePackage.MaxStaff.Value)
        {
            TempData["Error"] = $"Gói '{lot.ServicePackage.PackageName}' chỉ cho phép tối đa {lot.ServicePackage.MaxStaff} tài khoản nhân viên. Vui lòng nâng cấp gói dịch vụ!";
            return RedirectToAction(nameof(Staff));
        }

        if (!PasswordHelper.IsValidNew(password))
        {
            TempData["Error"] = PasswordHelper.PolicyMessage;
            return RedirectToAction(nameof(Staff));
        }
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
            fullName.Trim().Length > 120 || email.Trim().Length > 150 || phone?.Trim().Length > 20 ||
            !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email.Trim()))
        {
            TempData["Error"] = "Kiểm tra họ tên, email và số điện thoại.";
            return RedirectToAction(nameof(Staff));
        }
        var cleanEmail = email.Trim().ToLower();
        if (await _context.Users.AnyAsync(u => u.Email.ToLower() == cleanEmail))
        {
            TempData["Error"] = "Email nhân viên đã tồn tại.";
            return RedirectToAction(nameof(Staff));
        }

        _context.Users.Add(new User
        {
            FullName = fullName.Trim(),
            Email = cleanEmail,
            Phone = phone?.Trim() ?? string.Empty,
            PasswordHash = PasswordHelper.HashPassword(password),
            Role = UserRoles.Staff,
            IsActive = true,
            ParkingLotId = parkingLotId,
            Shift = string.IsNullOrWhiteSpace(shift) ? "Sáng (06:00 - 14:00)" : shift
        });
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Đã tạo tài khoản nhân viên {fullName} (Ca: {shift}).";
        return RedirectToAction(nameof(Staff));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStaff(int staffId, string fullName, string phone, int parkingLotId, string shift, Guid? sessionVersion = null)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length > 120 || phone?.Trim().Length > 20)
        {
            TempData["Error"] = "Kiểm tra họ tên và số điện thoại nhân viên.";
            return RedirectToAction(nameof(Staff));
        }

        string updatedName = "";
        await _ops.Write(async () =>
        {
            var lot = await _context.ParkingLots
                .Include(p => p.ServicePackage)
                .Include(p => p.StaffMembers)
                .FirstOrDefaultAsync(p => p.Id == parkingLotId && p.OwnerId == CurrentUserId)
                ?? throw new ParkingRule("Bạn không sở hữu bãi đích được chọn.");

            var staff = await _context.Users
                .Include(u => u.AssignedParkingLot)
                .FirstOrDefaultAsync(u => u.Id == staffId && u.Role == UserRoles.Staff &&
                    u.AssignedParkingLot != null && u.AssignedParkingLot.OwnerId == CurrentUserId)
                ?? throw new ParkingRule("Không tìm thấy nhân viên thuộc quyền quản lý.");

            if (sessionVersion.HasValue && staff.SessionVersion != sessionVersion.Value)
                throw new ParkingRule("Thông tin nhân viên vừa thay đổi. Vui lòng tải lại trang trước khi phân công.");

            if (staff.ParkingLotId != parkingLotId && lot.ServicePackage?.MaxStaff is int maxStaff &&
                lot.StaffMembers.Count(u => u.Id != staff.Id) >= maxStaff)
            {
                throw new ParkingRule($"Gói '{lot.ServicePackage.PackageName}' của bãi '{lot.Name}' chỉ cho phép tối đa {maxStaff} nhân viên.");
            }

            staff.FullName = fullName.Trim();
            staff.Phone = phone?.Trim() ?? string.Empty;
            staff.ParkingLotId = parkingLotId;
            staff.Shift = ShiftSchedule.NormalizeLabel(shift);
            updatedName = staff.FullName;
            return true;
        });

        TempData["Success"] = $"Đã cập nhật thông tin & ca trực cho {updatedName}.";
        return RedirectToAction(nameof(Staff));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetStaffPassword(int staffId, string? newPassword)
    {
        var staff = await _context.Users
            .Include(u => u.AssignedParkingLot)
            .FirstOrDefaultAsync(u => u.Id == staffId && u.Role == UserRoles.Staff && u.AssignedParkingLot!.OwnerId == CurrentUserId);
        if (staff == null) return NotFound();

        if (!PasswordHelper.IsValidNew(newPassword))
        {
            TempData["Error"] = PasswordHelper.PolicyMessage;
            return RedirectToAction(nameof(Staff));
        }
        staff.PasswordHash = PasswordHelper.HashPassword(newPassword!);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Đã cấp lại mật khẩu và thu hồi các phiên đăng nhập cũ.";
        return RedirectToAction(nameof(Staff));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStaffStatus(int staffId)
    {
        var staff = await _context.Users
            .Include(u => u.AssignedParkingLot)
            .FirstOrDefaultAsync(u => u.Id == staffId && u.Role == UserRoles.Staff && u.AssignedParkingLot!.OwnerId == CurrentUserId);

        if (staff == null) return NotFound();

        staff.IsActive = !staff.IsActive;
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Đã {(staff.IsActive ? "mở khóa" : "khóa")} tài khoản nhân viên {staff.FullName}.";
        return RedirectToAction(nameof(Staff));
    }

    // 4. GÓI DỊCH VỤ, CẤU HÌNH VIETQR & ĐỐI SOÁT GIAO DỊCH
    [HttpGet]
    public async Task<IActionResult> Billing(string? plate = null, int? lotId = null, DateTime? from = null, DateTime? to = null, int page = 1,
        int sessionPage = 1, int renewalPage = 1)
    {
        var lots = await _context.ParkingLots
            .Include(p => p.ServicePackage)
            .Where(p => p.OwnerId == CurrentUserId)
            .OrderBy(p => p.Id)
            .ToListAsync();
        ViewBag.ServicePackages = await _context.ServicePackages
            .Where(sp => sp.IsActive)
            .OrderBy(sp => sp.Price)
            .ToListAsync();

        if (!ModelState.IsValid) throw new ParkingRule("Kiểm tra bãi, ngày và số trang đã nhập.");
        var ledger = await _reports.GetBillingLedgerAsync(lots, lotId, from, to, plate, page, 20, renewalPage);
        var scopedLotIds = lotId.HasValue ? new List<int> { lotId.Value } : lots.Select(l => l.Id).ToList();

        var sessionsQuery = _context.ParkingSessions
            .Include(s => s.ParkingLot)
            .Where(s => scopedLotIds.Contains(s.ParkingLotId))
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(plate))
        {
            var term = PlateHelper.Normalize(plate);
            if (term.StartsWith("XE") && long.TryParse(term[2..], out var vehicleId))
                sessionsQuery = sessionsQuery.Where(s => s.VehicleId == vehicleId);
            else
                sessionsQuery = sessionsQuery.Where(s => s.LicensePlateNormalized.Contains(term));
        }

        ViewBag.PlateFilter = plate;
        ViewBag.PlanUsage = await PlanUsage.LoadAsync(_context, lots.Select(l => l.Id));
        ViewBag.Ledger = ledger;
        if (from.HasValue) sessionsQuery = sessionsQuery.Where(s => s.CheckInAt >= from.Value.Date);
        if (to.HasValue) sessionsQuery = sessionsQuery.Where(s => s.CheckInAt < to.Value.Date.AddDays(1));
        var history = await ReportPage.Sessions(sessionsQuery, sessionPage, "history");
        ViewBag.Sessions = history.Rows;
        ViewBag.SessionPage = history.Page;
        ViewBag.Transactions = ledger.TransactionsPage;

        return View(lots);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RenewalPreview(int lotId, int packageId, int periods)
    {
        var lot = await _context.ParkingLots.AsNoTracking()
            .SingleOrDefaultAsync(l => l.Id == lotId && l.OwnerId == CurrentUserId);
        var package = await _context.ServicePackages.AsNoTracking()
            .SingleOrDefaultAsync(p => p.PackageId == packageId && p.IsActive);
        if (lot == null || package == null || periods is < 1 or > 24)
            return BadRequest();
        var quote = RenewalQuote.Create(lot, CurrentUserId, package, periods, PlanExpiry.Now);
        var usage = await PlanUsage.LoadAsync(_context, new[] { lot.Id });
        if (!usage.TryGetValue(lot.Id, out var used)) return BadRequest();
        return Json(new {
            warning = used.Warning(package),
            lot.Name, lot.Address, current = lot.ServicePlanName, next = package.PackageName,
            quote.RequestId, quoteToken = _quotes.Protect(quote), quote.DurationDays,
            periodLabel = PricingService.PeriodLabel(quote.DurationDays, periods),
            quote.Price, total = periods * quote.Price, until = quote.NewExpiry.ToString("dd/MM/yyyy HH:mm"),
            validUntil = quote.ValidUntil.ToString("dd/MM/yyyy HH:mm:ss")
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RenewPlan(int parkingLotId, int packageId, int months,
        decimal? expectedUnitPrice, Guid requestId, string? quoteToken)
    {
        var quote = _quotes.Read(quoteToken);
        if (!ModelState.IsValid || requestId == Guid.Empty || requestId != quote.RequestId ||
            quote.OwnerId != CurrentUserId || quote.LotId != parkingLotId || quote.PackageId != packageId ||
            quote.Periods != months || quote.Price != expectedUnitPrice)
            throw new ParkingRule("Yêu cầu không khớp báo giá. Hãy chọn lại bãi, gói và số kỳ.");

        var (renewal, replayed) = await _ops.RenewServicePlan(quote);

        TempData["Success"] = replayed
            ? $"Yêu cầu gia hạn đã được xử lý trước đó (Chứng từ #{renewal.Id} · Hạn: {renewal.NewExpiresAt:dd/MM/yyyy HH:mm})."
            : $"Đã gia hạn mô phỏng '{renewal.PackageName}' (+{PricingService.PeriodLabel(quote.DurationDays, renewal.Periods)} · {renewal.Amount:N0}đ · Chứng từ #{renewal.Id} · Hạn mới: {renewal.NewExpiresAt:dd/MM/yyyy HH:mm}).";
        return RedirectToAction(nameof(Billing));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateBankConfig(int parkingLotId, string bankName, string bankAccountNumber, string bankAccountName)
    {
        var lot = await _context.ParkingLots.FirstOrDefaultAsync(p => p.Id == parkingLotId && p.OwnerId == CurrentUserId);
        if (lot == null) return NotFound();

        lot.BankName = bankName.Trim();
        lot.BankAccountNumber = bankAccountNumber.Trim();
        lot.BankAccountName = bankAccountName.Trim().ToUpperInvariant();
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Đã cập nhật tài khoản nhận tiền VietQR cho bãi '{lot.Name}'.";
        return RedirectToAction(nameof(Billing));
    }

    // Các action Tạo/Sửa bãi & Import CAD dùng chung cho trang Infrastructure
    public record CadCellDto(int Row, int Col, string CellType, string? SlotCode, string? Zone, string? Status, int Floor = 1);
    public record CadMapDto(int Rows, int Cols, List<CadCellDto> Cells);

    private static (double Lat, double Lng) GatePosition(string? latitude, string? longitude)
    {
        if (!double.TryParse(latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var lng) ||
            lat is not (>=-90 and <=90) || lng is not (>=-180 and <=180))
            throw new ParkingRule("Kiểm tra vĩ độ và kinh độ cổng.");
        return (lat,lng);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateGate(int lotId, string? latitude, string? longitude, int? capacity, bool verified)
    {
        var (lat,lng) = GatePosition(latitude,longitude);
        await _ops.Write(async () =>
        {
            var lot = await _ops.Lot(lotId);
            if (lot.OwnerId != CurrentUserId) throw new ParkingRule("Bạn không quản lý bãi này.");
            var moved = lot.GateLatitude != lat || lot.GateLongitude != lng;
            if (moved && !verified) throw new ParkingRule("Cần xác nhận tọa độ cổng trước khi thay vị trí cổng.");
            if ((moved || (verified && lot.DemoLocation)) && lot.Reservations.Count > 0)
                throw new ParkingRule("Chờ xử lý hết các suất giữ trước khi thay đổi vị trí cổng.");
            if (!lot.UsesMap)
            {
                if (capacity is not (>=1 and <=10000) || capacity < lot.Sessions.Count + lot.Reservations.Count)
                    throw new ParkingRule("Sức chứa phải đủ cho xe trong bãi và các suất đã giữ.");
                lot.Capacity = capacity;
            }
            lot.GateLatitude = lat;
            lot.GateLongitude = lng;
            if (verified) { lot.DemoLocation = false; lot.GateVerifiedUtc = DateTime.UtcNow; }
            return true;
        });
        TempData["Success"] = "Đã cập nhật thông tin cổng.";
        return RedirectToAction(nameof(Infrastructure),new {lotId});
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLot([FromForm] LotTerms terms, IFormFile? cadFile, int? capacity, string? latitude, string? longitude, bool usesMap)
    {
        if (!ModelState.IsValid) throw new ParkingRule("Kiểm tra lại định dạng thông tin bãi và bảng giá.");
        var lot = new ParkingLot { OwnerId = CurrentUserId, Status = ParkingLotStatuses.Pending };
        terms.Apply(lot, DateTime.UtcNow);
        var (lat,lng) = GatePosition(latitude, longitude);
        if(usesMap) throw new ParkingRule("Bãi mới chỉ quản lý theo sức chứa, không gán ô.");
        if(capacity is not (>=1 and <=10000))
            throw new ParkingRule("Kiểm tra tọa độ cổng và sức chứa.");
        lot.MapRows = 0;
        lot.MapCols = 0;
        lot.GateLatitude = lat;
        lot.GateLongitude = lng;
        lot.UsesMap = false;
        lot.Capacity = capacity;

        _context.ParkingLots.Add(lot);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Đã gửi yêu cầu duyệt bãi.";
        if (Request.Headers["X-Lot-Form"] == "1")
            return Json(new { redirect = Url.Action(nameof(Infrastructure), new { lotId = lot.Id }) });
        return RedirectToAction(nameof(Infrastructure), new { lotId = lot.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateLot(int id, [FromForm] LotTerms terms)
    {
        if (!ModelState.IsValid) throw new ParkingRule("Kiểm tra lại định dạng thông tin bãi và bảng giá.");
        if (!await _context.ParkingLots.AnyAsync(p=>p.Id==id && p.OwnerId==CurrentUserId)) return NotFound();
        var lot = await _ops.Write(async () =>
        {
            var current = await _ops.Lot(id);
            if (current.OwnerId != CurrentUserId) throw new ParkingRule("Bạn không quản lý bãi này.");
            terms.Apply(current, DateTime.UtcNow);
            return current;
        });
        TempData["Success"] = lot.Status == ParkingLotStatuses.Rejected
            ? $"Đã cập nhật '{lot.Name}'. Bấm 'Gửi duyệt lại' để chuyển hồ sơ sang chờ duyệt."
            : $"Đã cập nhật thông tin & bảng giá cho '{lot.Name}'.";
        if (Request.Headers["X-Lot-Form"] == "1")
            return Json(new { redirect = Url.Action(nameof(Infrastructure), new { lotId = lot.Id }) });
        return RedirectToAction(nameof(Infrastructure), new { lotId = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResubmitLot(int lotId, string? note = null)
    {
        var owns = await _context.ParkingLots.AsNoTracking().AnyAsync(p => p.Id == lotId && p.OwnerId == CurrentUserId);
        if (!owns) return NotFound();
        var lot = await _ops.ChangeLotStatus(lotId, "RESUBMIT", note);
        TempData["Success"] = $"Đã gửi duyệt lại hồ sơ bãi '{lot.Name}'.";
        return RedirectToAction(nameof(Infrastructure), new { lotId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportCadMap(int parkingLotId, IFormFile? cadFile)
    {
        var dto=await ReadMap(cadFile);
        await _ops.Write(async () =>
        {
            var lot=await _ops.Lot(parkingLotId);
            if(lot.OwnerId!=CurrentUserId || !lot.UsesMap) throw new ParkingRule("Bãi không hợp lệ.");
            if(lot.Sessions.Count>0 || lot.Reservations.Count>0 || lot.MapCells.Any(c=>c.Status!=SlotStatuses.Available))
                throw new ParkingRule("Cần đối chiếu xe, ô và suất giữ trước khi đổi bản đồ.");
            _context.ParkingMapCells.RemoveRange(lot.MapCells);
            await _context.SaveChangesAsync();
            lot.MapRows=dto.Rows;
            lot.MapCols=dto.Cols;
            lot.MapCells=Cells(dto);
            return true;
        });
        TempData["Success"]="Đã cập nhật sơ đồ.";
        return RedirectToAction(nameof(Infrastructure),new {lotId=parkingLotId});
    }

    private static List<ParkingMapCell> Cells(CadMapDto dto) => dto.Cells.Select(c=>new ParkingMapCell{
        Row=c.Row, Col=c.Col, Floor=c.Floor, SlotCode=c.SlotCode, Zone=c.Zone, CellType=c.CellType.ToUpperInvariant(),
        Status=c.Status?.ToUpperInvariant()??SlotStatuses.Available
    }).ToList();

    private static async Task<CadMapDto> ReadMap(IFormFile? file)
    {
        if(file==null || file.Length is 0 or > 2000000) throw new ParkingRule("Cần sơ đồ JSON tối đa 2 MB.");
        try
        {
            using var stream=file.OpenReadStream();
            var dto=await JsonSerializer.DeserializeAsync<CadMapDto>(stream,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
            if (dto?.Cells != null)
            {
                var bad = dto.Cells.FirstOrDefault(c=>c!=null && (c.Floor is <1 or >20 || c.Row<0 || c.Row>=dto.Rows || c.Col<0 || c.Col>=dto.Cols));
                if (bad != null) throw new ParkingRule($"Ô ngoài sơ đồ ở tầng {bad.Floor}, hàng {bad.Row}, cột {bad.Col}.");
            }
            if(dto==null || dto.Rows is <1 or >100 || dto.Cols is <1 or >100 || dto.Cells==null ||
                dto.Cells.Count>10000 || dto.Cells.Any(c=>c==null || string.IsNullOrWhiteSpace(c.CellType) ||
                c.Floor is <1 or >20 || c.Row<0 || c.Row>=dto.Rows || c.Col<0 || c.Col>=dto.Cols ||
                c.SlotCode?.Length>20 || c.Zone?.Length>50) ||
                dto.Cells.DistinctBy(c=>(c.Row,c.Col,c.Floor)).Count()!=dto.Cells.Count) throw new JsonException();
            var cells=Cells(dto);
            var slots=cells.Where(c=>c.CellType==MapCellTypes.Slot).ToList();
            if(slots.Count==0 || slots.Any(s=>string.IsNullOrWhiteSpace(s.SlotCode)) ||
                slots.DistinctBy(s=>(s.Floor,s.SlotCode!.Trim().ToUpperInvariant())).Count()!=slots.Count ||
                cells.Any(c=>c.CellType is not ("ROAD" or "SLOT" or "WALL" or "ENTRANCE" or "EXIT" or "RAMP_UP" or "RAMP_DOWN" or "EMPTY")
                  || c.Status is not ("AVAILABLE" or "OCCUPIED" or "MAINTENANCE")) ||
                !cells.Any(c=>c.CellType==MapCellTypes.Exit) || cells.Count(c=>c.CellType==MapCellTypes.Entrance)!=1)
                throw new JsonException();
            var reachable = Availability.Reachable(new ParkingLot{MapRows=dto.Rows,MapCols=dto.Cols,MapCells=cells});
            var isolated = slots.Except(reachable).FirstOrDefault();
            if (isolated != null) throw new ParkingRule($"Không có đường từ cổng đến ô {isolated.SlotCode} ở tầng {isolated.Floor}. Kiểm tra lối đi và dốc nối tầng.");
            return dto;
        }
        catch(JsonException){throw new ParkingRule("Kiểm tra kích thước, tọa độ, mã ô, cổng, đường đi và dốc nối tầng của sơ đồ.");}
    }
}
