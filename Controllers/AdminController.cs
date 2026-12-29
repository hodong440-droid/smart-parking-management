using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Admin)]
public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly ParkingOperations _ops;
    private readonly ReportingService _reports;

    public AdminController(AppDbContext context, ParkingOperations ops, ReportingService reports)
    {
        _context = context;
        _ops = ops;
        _reports = reports;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewBag.UnstaffedNames = await _context.ParkingLots.UnstaffedNamesAsync(_context.Users);
        var allLots = await _context.ParkingLots.AsNoTracking()
            .Include(l => l.Owner)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
        var allLotIds = allLots.Select(l => l.Id).ToList();
        var rev = await _reports.GetParkingRevenueAsync(allLotIds, DateTime.Now);

        ViewBag.TotalLots = allLotIds.Count;
        ViewBag.PendingLotsCount = allLots.Count(l => l.Status == ParkingLotStatuses.Pending);
        ViewBag.PendingLots = allLots.Where(l => l.Status == ParkingLotStatuses.Pending).Take(5).ToList();
        var userCounts = await _context.Users.GroupBy(u => u.IsActive)
            .Select(g => new { Active = g.Key, Count = g.Count() }).ToListAsync();
        ViewBag.TotalUsers = userCounts.Sum(g => g.Count);
        ViewBag.ActiveUsersCount = userCounts.Where(g => g.Active).Sum(g => g.Count);
        ViewBag.RecentUsers = await _context.Users.AsNoTracking()
            .Include(u => u.AssignedParkingLot)
            .Include(u => u.OwnedParkingLots)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.Id)
            .Take(6)
            .ToListAsync();
        ViewBag.PackagesSummary = await _context.ServicePackages.AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Price)
            .ToListAsync();
        ViewBag.LotCountsByPackage = allLots
            .Where(l => l.ServicePackageId.HasValue)
            .GroupBy(l => l.ServicePackageId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        var todayUtcStart = AuditPage.StartUtc(DateOnly.FromDateTime(AuditPage.LocalTime(DateTime.UtcNow)));
        ViewBag.TodayAuditCount = await _context.AuditEvents.AsNoTracking()
            .CountAsync(a => a.OccurredUtc >= todayUtcStart);
        ViewBag.RecentAudit = await _context.AuditEvents.AsNoTracking()
            .OrderByDescending(a => a.Id)
            .Take(5)
            .ToListAsync();
        ViewBag.LotNames = allLots.ToDictionary(l => l.Id, l => l.Name);

        var approvedCapLots = await _context.ParkingLots.AsNoTracking()
            .Where(l => l.Status == ParkingLotStatuses.Approved || l.Status == ParkingLotStatuses.Suspended)
            .WithCapacity()
            .ToListAsync();
        var utcNow = DateTime.UtcNow;
        var localNow = utcNow.ToLocalTime();
        var capStates = approvedCapLots.Select(l => Availability.For(l, utcNow)).ToList();
        ViewBag.TotalCap = capStates.Sum(s => s.Total);
        ViewBag.TotalFree = capStates.Sum(s => s.Free);
        ViewBag.TotalUsed = capStates.Sum(s => s.Total - s.Free);
        ViewBag.TotalBlocked = capStates.Sum(s => s.Blocked);
        ViewBag.TotalHeld = capStates.Sum(s => s.Held);
        ViewBag.TotalInside = capStates.Sum(s => s.Inside);
        ViewBag.TotalBookable = approvedCapLots.Zip(capStates)
            .Where(pair => pair.Second.Verified && pair.First.Status == ParkingLotStatuses.Approved
                && Availability.Open(pair.First.OpenHours, localNow))
            .Sum(pair => pair.Second.Free);

        var sessions = await _context.ParkingSessions.GroupBy(s => s.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        ViewBag.TotalSessions = sessions.Sum(g => g.Count);
        ViewBag.ActiveParkingCount = sessions.Where(g => g.Status == SessionStatuses.Parking || g.Status == SessionStatuses.Paid)
            .Sum(g => g.Count);
        ViewBag.TodayRevenue = rev.TodayRevenue;
        ViewBag.TotalRevenue = rev.TotalVerifiedRevenue;
        ViewBag.SimulatedPlanRevenue = await _context.ServiceRenewals.AsNoTracking()
            .Where(r => r.Source == RenewalSources.DemoRenewal)
            .SumAsync(r => (decimal?)r.Amount) ?? 0m;
        ViewBag.ChartLabels = rev.ChartLabels;
        ViewBag.ChartValues = rev.ChartValues;

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Lots(string? lotStatus = null)
    {
        var query = _context.ParkingLots
            .Include(p => p.Owner)
            .WithCapacity()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(lotStatus))
        {
            query = query.Where(l => l.Status == lotStatus);
        }

        var lots = await query
            .OrderByDescending(p => p.Status == ParkingLotStatuses.Pending)
            .ThenByDescending(p => p.CreatedAt)
            .ToListAsync();

        ViewBag.SelectedLotStatus = lotStatus;
        return View(lots);
    }

    [HttpGet]
    public async Task<IActionResult> Users()
    {
        var users = await _context.Users
            .Include(u => u.AssignedParkingLot)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.Id)
            .ToListAsync();

        return View(users);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOwner(string fullName, string email, string phone, string password)
    {
        if (!PasswordHelper.IsValidNew(password))
        {
            TempData["Error"] = PasswordHelper.PolicyMessage;
            return RedirectToAction(nameof(Users));
        }
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
            fullName.Trim().Length > 120 || email.Trim().Length > 150 || phone?.Trim().Length > 20 ||
            !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email.Trim()))
        {
            TempData["Error"] = "Kiểm tra họ tên, email và số điện thoại.";
            return RedirectToAction(nameof(Users));
        }
        var cleanEmail = email.Trim().ToLower();
        if (await _context.Users.AnyAsync(u => u.Email.ToLower() == cleanEmail))
        {
            TempData["Error"] = "Email này đã tồn tại trong hệ thống.";
            return RedirectToAction(nameof(Users));
        }

        _context.Users.Add(new User
        {
            FullName = fullName.Trim(),
            Email = cleanEmail,
            Phone = phone?.Trim() ?? string.Empty,
            PasswordHash = PasswordHelper.HashPassword(password),
            Role = UserRoles.Owner,
            IsActive = true
        });
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Đã tạo tài khoản Chủ bãi (Owner): {fullName} ({cleanEmail}).";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveLot(int id, string? returnTo = null)
    {
        var lot = await _ops.ChangeLotStatus(id, "APPROVE");
        TempData["Success"] = $"Đã duyệt bãi đỗ '{lot.Name}'.";
        return returnTo == "Index" ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Lots));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectLot(int id, string? reason = null, string? returnTo = null)
    {
        var lot = await _ops.ChangeLotStatus(id, "REJECT", string.IsNullOrWhiteSpace(reason) ? "Hồ sơ bãi chưa đạt yêu cầu xét duyệt" : reason);
        TempData["Success"] = $"Đã từ chối bãi đỗ '{lot.Name}'.";
        return returnTo == "Index" ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Lots));
    }

    [HttpGet]
    public async Task<IActionResult> LotDetails(int id)
    {
        var lot = await _context.ParkingLots
            .Include(p => p.Owner)
            .Include(p => p.StaffMembers)
            .WithCapacity()
            .Include(p => p.ServicePackage)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (lot == null) return NotFound();

        var sessions = await _context.ParkingSessions
            .Where(s => s.ParkingLotId == id)
            .OrderByDescending(s => s.UpdatedAt)
            .Take(50)
            .ToListAsync();

        var state=Availability.For(lot,DateTime.UtcNow);
        if(lot.AiSlotMonitoringEnabled){
            ViewBag.RoiCount=await _context.SlotCameraRois.CountAsync(r=>r.ParkingLotId==id && r.IsActive);
            ViewBag.ObservationCount=await _context.SlotObservations.CountAsync(r=>r.ParkingLotId==id);
            ViewBag.AssignedStaffCount=await _context.Users.CountAsync(u=>u.ParkingLotId==id && u.Role==UserRoles.Staff && u.IsActive);
        }
        ViewBag.TotalSlots = state.Total;
        ViewBag.HeldSlots=state.Held;
        ViewBag.BlockedSlots=state.Blocked;
        ViewBag.OccupiedSlots = state.Inside;
        ViewBag.AvailableSlots = state.Free;
        ViewBag.StateLabel=state.Label;
        ViewBag.OccupancyPercent = state.Total>0 ? Math.Round((state.Total-state.Free)*100.0/state.Total,1) : 0;
        ViewBag.Zones = lot.UsesMap ? lot.MapCells.Select(c => c.Zone).OfType<string>().Distinct().ToList() : new List<string>();
        ViewBag.FloorsCount = lot.UsesMap ? lot.MapCells.Select(c => c.Floor).Distinct().Count() : 0;
        ViewBag.CoordText = lot.GateLatitude==null ? "Chưa xác minh" : $"{lot.GateLatitude:F5}, {lot.GateLongitude:F5}"+(lot.DemoLocation?" (mẫu)":"");

        ViewBag.ServicePlanName = lot.ServicePackage?.PackageName ?? lot.ServicePlanName;
        ViewBag.ServicePlanExpiry = lot.ServicePlanExpiresAt;
        ViewBag.PlanUsage = await PlanUsage.LoadAsync(_context, new[] { lot.Id });
        ViewBag.ServicePackages = await _context.ServicePackages
            .Where(sp => sp.IsActive)
            .OrderBy(sp => sp.Price)
            .ToListAsync();

        // Lịch sử sự cố & thao tác thủ công của bãi
        ViewBag.IncidentLogs = sessions
            .Where(s => s.Status == SessionStatuses.Expired || !string.IsNullOrWhiteSpace(s.Note))
            .OrderByDescending(s => s.UpdatedAt)
            .ToList();
        ViewBag.LotIncidents = await _context.Incidents.AsNoTracking()
            .Where(i => i.ParkingLotId == id)
            .OrderBy(i => i.Status == IncidentStatuses.Resolved)
            .ThenByDescending(i => i.CreatedUtc)
            .Take(40)
            .ToListAsync();

        return View(lot);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SuspendLot(int id, string? reason = null)
    {
        var current = await _context.ParkingLots.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => p.Status)
            .SingleOrDefaultAsync();
        if (current == null) return NotFound();
        if (current != ParkingLotStatuses.Approved && current != ParkingLotStatuses.Suspended)
            throw new ParkingRule("Chỉ có thể tạm khóa bãi đã duyệt hoặc mở lại bãi đang tạm khóa.");

        var targetAction = current == ParkingLotStatuses.Suspended ? "REOPEN" : "SUSPEND";
        var lot = await _ops.ChangeLotStatus(id, targetAction, reason);

        TempData["Success"] = lot.Status == ParkingLotStatuses.Suspended
            ? $"Đã tạm khóa hoạt động bãi '{lot.Name}'."
            : $"Đã mở lại hoạt động bãi '{lot.Name}'.";
        return RedirectToAction(nameof(LotDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetOwnerPassword(int userId, int lotId, string? newPassword)
    {
        var owner = await _context.Users.SingleOrDefaultAsync(u => u.Id == userId &&
            u.Role == UserRoles.Owner && u.OwnedParkingLots.Any(p => p.Id == lotId));
        if (owner == null) return NotFound();
        _context.AuditLotId = lotId;

        if (!PasswordHelper.IsValidNew(newPassword))
        {
            TempData["Error"] = PasswordHelper.PolicyMessage;
            return RedirectToAction(nameof(LotDetails), new { id = lotId });
        }
        owner.PasswordHash = PasswordHelper.HashPassword(newPassword!);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Đã cấp lại mật khẩu và thu hồi các phiên đăng nhập cũ.";
        return RedirectToAction(nameof(LotDetails), new { id = lotId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserFromLot(int userId, int lotId)
    {
        if (userId == CurrentUserId)
        {
            TempData["Error"] = "Không thể tự khóa tài khoản Quản trị viên.";
            return RedirectToAction(nameof(LotDetails), new { id = lotId });
        }

        var user = await _context.Users.SingleOrDefaultAsync(u => u.Id == userId &&
            ((u.Role == UserRoles.Owner && u.OwnedParkingLots.Any(p => p.Id == lotId)) ||
             (u.Role == UserRoles.Staff && u.ParkingLotId == lotId)));
        if (user == null) return NotFound();
        _context.AuditLotId = lotId;

        user.IsActive = !user.IsActive;
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Đã {(user.IsActive ? "mở khóa" : "khóa")} tài khoản {user.FullName} ({user.Role}).";
        return RedirectToAction(nameof(LotDetails), new { id = lotId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserActive(int id, string? returnTo = null)
    {
        if (id == CurrentUserId)
        {
            TempData["Error"] = "Không thể tự khóa tài khoản Quản trị viên đang đăng nhập.";
            return returnTo == "Index" ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Users));
        }

        var user = await _context.Users.SingleOrDefaultAsync(u => u.Id == id &&
            (u.Role == UserRoles.Owner || u.Role == UserRoles.Staff));
        if (user == null) return NotFound();

        user.IsActive = !user.IsActive;
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Đã {(user.IsActive ? "mở khóa" : "khóa")} tài khoản {user.Email}.";
        return returnTo == "Index" ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> ServicePlans(string? status = null, string? q = null, int renewalPage = 1)
    {
        var allLots = await _context.ParkingLots
            .Include(p => p.Owner)
            .Include(p => p.ServicePackage)
            .OrderBy(p => p.ServicePlanExpiresAt)
            .ToListAsync();

        var packages = await _context.ServicePackages
            .OrderBy(sp => sp.Price)
            .ToListAsync();

        var now = SmartParking.Services.PlanExpiry.Now;
        ViewBag.PlanNow = now;
        var soonThreshold = now.AddDays(7);

        ViewBag.TotalCount = allLots.Count;
        ViewBag.ActiveCount = allLots.Count(l => l.ServicePlanExpiresAt > soonThreshold);
        ViewBag.ExpiringSoonCount = allLots.Count(l => l.ServicePlanExpiresAt > now && l.ServicePlanExpiresAt <= soonThreshold);
        ViewBag.ExpiredCount = allLots.Count(l => l.ServicePlanExpiresAt <= now);
        ViewBag.SelectedStatus = status;
        ViewBag.SearchQuery = q;
        ViewBag.Packages = packages;

        IEnumerable<ParkingLot> filtered = allLots;

        if (status == "active")
            filtered = filtered.Where(l => l.ServicePlanExpiresAt > soonThreshold);
        else if (status == "expiring")
            filtered = filtered.Where(l => l.ServicePlanExpiresAt > now && l.ServicePlanExpiresAt <= soonThreshold);
        else if (status == "expired")
            filtered = filtered.Where(l => l.ServicePlanExpiresAt <= now);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            filtered = filtered.Where(l =>
                l.Name.ToLowerInvariant().Contains(term) ||
                (l.Owner != null && (l.Owner.FullName.ToLowerInvariant().Contains(term) || l.Owner.Email.ToLowerInvariant().Contains(term))));
        }

        var visibleLots = filtered.ToList();
        ViewBag.PlanUsage = await PlanUsage.LoadAsync(_context, visibleLots.Select(l => l.Id));
        ViewBag.PlanLedger = await _reports.GetBillingLedgerAsync(visibleLots, renewalPage: renewalPage, renewalPageSize: 15);
        return View(visibleLots);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateServicePlan(int parkingLotId, int packageId, int addMonths = 0, DateTime? customExpiryDate = null, string? reason = null, string? returnTo = null)
    {
        var exists = await _context.ParkingLots.AsNoTracking().AnyAsync(p => p.Id == parkingLotId);
        if (!exists) return NotFound();

        var adj = await _ops.AdjustServicePlan(parkingLotId, CurrentUserId, packageId, addMonths, customExpiryDate, expireNow: false, reason);
        TempData["Success"] = $"Đã ghi điều chỉnh quản trị #{adj.Id} cho '{adj.PackageName}' (Hạn: {adj.PreviousExpiresAt:dd/MM/yyyy} → {adj.NewExpiresAt:dd/MM/yyyy} · Không ghi doanh thu).";

        if (returnTo == "LotDetails")
            return RedirectToAction(nameof(LotDetails), new { id = parkingLotId });

        return RedirectToAction(nameof(ServicePlans));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePackage(
        int packageId,
        string packageName,
        string? description,
        decimal price,
        int durationDays,
        int? maxParkingLots,
        int? maxSlotsPerLot,
        int? maxLanes,
        int? maxStaff,
        bool allowAutoBarrier,
        bool allowSlotSensor,
        bool allowExportReport,
        bool isActive)
    {
        if (durationDays is < 1 or > 3650 || price < 0 || !ModelState.IsValid)
            throw new ParkingRule("Kiểm tra giá và độ dài kỳ từ 1 đến 3.650 ngày.");
        if (string.IsNullOrWhiteSpace(packageName))
        {
            TempData["Error"] = "Tên gói dịch vụ không được để trống.";
            return RedirectToAction(nameof(ServicePlans));
        }

        ServicePackage? pkg;
        if (packageId > 0)
        {
            pkg = await _context.ServicePackages.FindAsync(packageId);
            if (pkg == null) return NotFound();
        }
        else
        {
            pkg = new ServicePackage();
            _context.ServicePackages.Add(pkg);
        }

        pkg.PackageName = packageName.Trim();
        pkg.Description = description?.Trim() ?? string.Empty;
        pkg.Price = Math.Max(0, price);
        pkg.DurationDays = durationDays;
        if (packageId <= 0 || Request.Form.ContainsKey("maxParkingLots")) pkg.MaxParkingLots = maxParkingLots > 0 ? maxParkingLots : null;
        if (packageId <= 0 || Request.Form.ContainsKey("maxSlotsPerLot")) pkg.MaxSlotsPerLot = maxSlotsPerLot > 0 ? maxSlotsPerLot : null;
        pkg.MaxLanes = maxLanes > 0 ? maxLanes : null;
        pkg.MaxStaff = maxStaff > 0 ? maxStaff : null;
        if (packageId <= 0 || Request.Form.ContainsKey("allowAutoBarrier")) pkg.AllowAutoBarrier = allowAutoBarrier;
        if (packageId <= 0 || Request.Form.ContainsKey("allowSlotSensor")) pkg.AllowSlotSensor = allowSlotSensor;
        if (packageId <= 0 || Request.Form.ContainsKey("allowExportReport")) pkg.AllowExportReport = allowExportReport;
        pkg.IsActive = isActive;

        await _context.SaveChangesAsync();

        // Đồng bộ tên gói cho các bãi đang gán gói này
        if (packageId > 0)
        {
            var linkedLots = await _context.ParkingLots.Where(p => p.ServicePackageId == pkg.PackageId).ToListAsync();
            foreach (var l in linkedLots)
            {
                l.ServicePlanName = pkg.PackageName;
            }
            await _context.SaveChangesAsync();
        }

        TempData["Success"] = $"Đã lưu cấu hình gói '{pkg.PackageName}'.";
        return RedirectToAction(nameof(ServicePlans));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePackageActive(int packageId)
    {
        var pkg = await _context.ServicePackages.FindAsync(packageId);
        if (pkg == null) return NotFound();

        pkg.IsActive = !pkg.IsActive;
        await _context.SaveChangesAsync();
        TempData["Success"] = $"Đã {(pkg.IsActive ? "kích hoạt" : "tạm ẩn")} gói '{pkg.PackageName}'.";
        return RedirectToAction(nameof(ServicePlans));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExpireServicePlan(int parkingLotId, string? reason = null, string? returnTo = null)
    {
        var exists = await _context.ParkingLots.AsNoTracking().AnyAsync(p => p.Id == parkingLotId);
        if (!exists) return NotFound();

        var adj = await _ops.AdjustServicePlan(
            parkingLotId, CurrentUserId, null, 0, null, expireNow: true,
            string.IsNullOrWhiteSpace(reason) ? "Quản trị chuyển trạng thái gói sang hết hạn" : reason);
        TempData["Success"] = $"Đã ghi điều chỉnh #{adj.Id} chuyển gói sang Hết hạn (không tính doanh thu).";

        if (returnTo == "LotDetails")
            return RedirectToAction(nameof(LotDetails), new { id = parkingLotId });

        return RedirectToAction(nameof(ServicePlans));
    }
}
