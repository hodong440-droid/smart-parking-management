using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[Authorize(Roles = UserRoles.Admin + "," + UserRoles.Owner)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(AppDbContext db, ReportingService reports) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? lotId, DateOnly? date, CancellationToken ct,
        string period = "month", bool csv = false)
    {
        var today = PlanExpiry.Now.Date;
        var day = date?.ToDateTime(TimeOnly.MinValue) ?? today;
        if (!ModelState.IsValid || day.Year < 1753 || day > today || period is not ("day" or "month" or "year"))
            return BadRequest("Kỳ báo cáo không hợp lệ.");
        var report = await reports.RevenueAsync(DashboardLots.For(db,User),lotId,period,day,ct);
        if (report == null) return NotFound();
        if (!csv) return View(report);
        return File(Export(report), "text/csv; charset=utf-8", $"doanh-thu-{report.Start:yyyyMMdd}-{period}.csv");
    }

    [HttpGet, Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> Occupancy([FromServices] OccupancyReport service, int? lotId, DateOnly? date, CancellationToken ct)
    {
        var now = PlanExpiry.Now;
        var day = date?.ToDateTime(TimeOnly.MinValue) ?? now.Date;
        if (!ModelState.IsValid || day.Year < 1753 || day > now.Date) return BadRequest();
        var model = await service.GetAsync(DashboardLots.For(db,User),lotId,day,now,ct);
        return model == null ? NotFound() : View("~/Views/Owner/Occupancy.cshtml",model);
    }

    private static byte[] Export(RevenueReport report)
    {
        static string Cell(string name)
        {
            var text = name.Replace('\r',' ').Replace('\n',' ').Trim();
            if (text.Length>0 && "=+-@".Contains(text[0])) text="'"+text;
            return "\"" + text.Replace("\"","\"\"") + "\"";
        }
        var output = new StringBuilder("\uFEFF");
        output.AppendLine("Từ ngày,Đến ngày,Mã bãi,Bãi đỗ,Giao dịch,Phí gửi xe,Cọc trong phí,Cọc đầu kỳ,Nhận cọc,Đã khấu trừ,Hoàn cọc,Mất cọc,Cọc cuối kỳ,Phí thiếu ngày ngoài kỳ");
        var fees = report.Valid.ToLookup(f=>f.LotId);
        var deposits = report.Deposits.ToDictionary(d=>d.LotId);
        var missing = report.Fees.Where(f=>f.Slot<0).ToDictionary(f=>f.LotId,f=>f.Fees);
        foreach (var lot in report.Lots)
        {
            var d = deposits.GetValueOrDefault(lot.Id) ?? new DepositBalance(lot.Id,0,0,0,0,0,0);
            var rows = fees[lot.Id];
            output.AppendLine(FormattableString.Invariant($"{report.Start:yyyy-MM-dd},{report.End.AddDays(-1):yyyy-MM-dd},{lot.Id},{Cell(lot.Name)},{rows.Sum(x=>x.Count)},{rows.Sum(x=>x.Fees)},{rows.Sum(x=>x.Credit)},{d.Opening},{d.Received},{d.Applied},{d.Refunded},{d.Forfeited},{d.Closing},{missing.GetValueOrDefault(lot.Id)}"));
        }
        return Encoding.UTF8.GetBytes(output.ToString());
    }
}
