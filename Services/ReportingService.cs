using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public record PaymentDiscrepancy(
    long SessionId,
    int ParkingLotId,
    string LotName,
    string Plate,
    string SessionStatus,
    decimal SessionAmountPaid,
    decimal VerifiedTransactionSum,
    decimal Difference,
    string Explanation);

public record PlanLedgerStatus(
    int ParkingLotId,
    string LotName,
    DateTime CurrentExpiresAt,
    DateTime? LastRecordedExpiresAt,
    string State,
    string Explanation);

public record RevenueSummary(
    decimal TodayRevenue,
    decimal MonthRevenue,
    decimal TotalVerifiedRevenue,
    decimal MorningRevenue,
    decimal AfternoonRevenue,
    decimal NightRevenue,
    int MissingPaidAtCount,
    decimal MissingPaidAtSum,
    List<string> ChartLabels,
    List<decimal> ChartValues);

public record BillingLedger(
    int? SelectedLotId,
    DateTime? FromDate,
    DateTime? ToDate,
    int TotalTransactionsCount,
    decimal TotalTransactionsAmount,
    ReportPage PaymentPage,
    ReportPage RenewalPage,
    List<PaymentTransaction> TransactionsPage,
    List<PaymentDiscrepancy> Discrepancies,
    int MissingPaidAtCount,
    decimal MissingPaidAtAmount,
    List<ServiceRenewal> Renewals,
    decimal TotalSimulatedPlanRevenue,
    int AdminAdjustmentCount,
    List<PlanLedgerStatus> PlanStatuses);

public partial class ReportingService(AppDbContext db)
{
    public async Task<RevenueSummary> GetParkingRevenueAsync(IReadOnlyCollection<int> lotIds, DateTime now)
    {
        var today = now.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var nextMonth = monthStart.AddMonths(1);
        var last7Start = today.AddDays(-6);
        var (morningWin, afternoonWin, nightWin) = ShiftSchedule.OperationalDay(now);

        if (lotIds.Count == 0)
        {
            var emptyDays = Enumerable.Range(0, 7).Select(i => last7Start.AddDays(i).ToString("dd/MM")).ToList();
            return new RevenueSummary(0, 0, 0, 0, 0, 0, 0, 0, emptyDays, Enumerable.Repeat(0m, 7).ToList());
        }

        var completedQuery = db.PaymentTransactions.AsNoTracking()
            .Where(t => t.Session != null && lotIds.Contains(t.Session.ParkingLotId) && t.Status == PaymentStatuses.Completed);

        var tomorrow = today.AddDays(1);
        var summary = await completedQuery.GroupBy(_ => 1).Select(g => new
        {
            Missing = g.Count(t => !t.PaidAt.HasValue),
            MissingAmount = g.Sum(t => t.PaidAt == null ? t.Amount : 0m),
            Total = g.Sum(t => t.PaidAt != null ? t.Amount : 0m),
            Month = g.Sum(t => t.PaidAt >= monthStart && t.PaidAt < nextMonth ? t.Amount : 0m),
            Morning = g.Sum(t => t.PaidAt >= morningWin.Start && t.PaidAt < morningWin.End ? t.Amount : 0m),
            Afternoon = g.Sum(t => t.PaidAt >= afternoonWin.Start && t.PaidAt < afternoonWin.End ? t.Amount : 0m),
            Night = g.Sum(t => t.PaidAt >= nightWin.Start && t.PaidAt < nightWin.End ? t.Amount : 0m)
        }).SingleOrDefaultAsync();

        var daily = await completedQuery.Where(t => t.PaidAt >= last7Start && t.PaidAt < tomorrow)
            .GroupBy(t => t.PaidAt!.Value.Date)
            .Select(g => new { Day = g.Key, Amount = g.Sum(t => t.Amount) })
            .ToDictionaryAsync(x => x.Day, x => x.Amount);
        var days = Enumerable.Range(0, 7).Select(i => last7Start.AddDays(i)).ToList();
        return new RevenueSummary(
            daily.GetValueOrDefault(today), summary?.Month ?? 0m, summary?.Total ?? 0m,
            summary?.Morning ?? 0m, summary?.Afternoon ?? 0m, summary?.Night ?? 0m,
            summary?.Missing ?? 0, summary?.MissingAmount ?? 0m,
            days.Select(d => d.ToString("dd/MM")).ToList(),
            days.Select(d => daily.GetValueOrDefault(d)).ToList());
    }

    public async Task<BillingLedger> GetBillingLedgerAsync(
        IReadOnlyCollection<ParkingLot> authorizedLots,
        int? filterLotId = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? plate = null,
        int page = 1,
        int pageSize = 20,
        int renewalPage = 1,
        int renewalPageSize = 20)
    {
        if (fromDate?.Date > toDate?.Date || toDate?.Date == DateTime.MaxValue.Date)
            throw new ParkingRule("Khoảng ngày không hợp lệ. Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        var authorizedIds = authorizedLots.Select(l => l.Id).ToHashSet();
        if (filterLotId.HasValue && !authorizedIds.Contains(filterLotId.Value))
            throw new ParkingRule("Bạn không có quyền truy cập báo cáo của bãi này.");

        var scopedIds = filterLotId.HasValue ? new List<int> { filterLotId.Value } : authorizedIds.ToList();
        var scopedLots = filterLotId.HasValue
            ? authorizedLots.Where(l => l.Id == filterLotId.Value).ToList()
            : authorizedLots.ToList();

        var txQuery = db.PaymentTransactions.AsNoTracking()
            .Include(t => t.Session).ThenInclude(s => s!.ParkingLot)
            .Where(t => t.Session != null && scopedIds.Contains(t.Session.ParkingLotId) && t.Status == PaymentStatuses.Completed);

        if (!string.IsNullOrWhiteSpace(plate))
        {
            var term = Helpers.PlateHelper.Normalize(plate);
            if (term.StartsWith("XE") && long.TryParse(term[2..], out var vehicleId))
                txQuery = txQuery.Where(t => t.Session!.VehicleId == vehicleId);
            else
                txQuery = txQuery.Where(t => t.Session!.LicensePlateNormalized.Contains(term));
        }

        var missingPaid = await txQuery
            .Where(t => !t.PaidAt.HasValue)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Sum = g.Sum(x => x.Amount) })
            .FirstOrDefaultAsync();

        var validTxQuery = txQuery.Where(t => t.PaidAt.HasValue);
        if (fromDate.HasValue)
        {
            var start = fromDate.Value.Date;
            validTxQuery = validTxQuery.Where(t => t.PaidAt!.Value >= start);
        }
        if (toDate.HasValue)
        {
            var endExclusive = toDate.Value.Date.AddDays(1);
            validTxQuery = validTxQuery.Where(t => t.PaidAt!.Value < endExclusive);
        }

        var totals = await validTxQuery.GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Amount = g.Sum(t => t.Amount) }).SingleOrDefaultAsync();
        var totalTxCount = totals?.Count ?? 0;
        var totalTxAmount = totals?.Amount ?? 0m;
        var payments = new ReportPage("page", "payments", "Thu phí gửi xe", totalTxCount, Math.Clamp(pageSize, 5, 100), page);

        var txPage = await validTxQuery
            .OrderByDescending(t => t.PaidAt)
            .ThenByDescending(t => t.Id)
            .Skip(payments.Offset).Take(payments.Size)
            .ToListAsync();

        // Đối soát toàn lịch sử theo từng lượt trong phạm vi đã chọn: phát hiện lượt thiếu chứng từ hoặc lệch tổng.
        var verified = db.PaymentTransactions
            .Where(t => t.Status == PaymentStatuses.Completed && t.PaidAt.HasValue &&
                scopedIds.Contains(t.Session!.ParkingLotId))
            .GroupBy(t => t.SessionId)
            .Select(g => new { SessionId = g.Key, Amount = (decimal?)g.Sum(t => t.Amount) });
        var sessionSums = await (
            from s in db.ParkingSessions.AsNoTracking()
            where scopedIds.Contains(s.ParkingLotId)
            join v in verified on s.Id equals v.SessionId into matches
            from v in matches.DefaultIfEmpty()
            let sum = v.Amount ?? 0m
            where s.AmountPaid != sum
            orderby s.Id descending
            select new
            {
                s.Id, s.ParkingLotId, LotName = s.ParkingLot!.Name,
                s.LicensePlateNormalized, s.Status, s.AmountPaid, VerifiedSum = sum
            }).ToListAsync();

        var discrepancies = sessionSums.Select(x => new PaymentDiscrepancy(
            x.Id,
            x.ParkingLotId,
            x.LotName,
            x.LicensePlateNormalized,
            x.Status,
            x.AmountPaid,
            x.VerifiedSum,
            x.AmountPaid - x.VerifiedSum,
            x.VerifiedSum == 0 && x.AmountPaid > 0
                ? "Dữ liệu lịch sử thiếu chứng từ PaymentTransactions (không tự tạo chứng từ bù)"
                : "Tổng đã trả trên lượt lệch với tổng giao dịch COMPLETED có ngày trả"
        )).ToList();

        // Sổ gia hạn gói dịch vụ độc lập (D02 / 010)
        var renewalsQuery = db.ServiceRenewals.AsNoTracking()
            .Include(r => r.ParkingLot)
            .Where(r => scopedIds.Contains(r.ParkingLotId));
        if (fromDate.HasValue)
            renewalsQuery = renewalsQuery.Where(r => r.CreatedAt >= fromDate.Value.Date);
        if (toDate.HasValue)
            renewalsQuery = renewalsQuery.Where(r => r.CreatedAt < toDate.Value.Date.AddDays(1));

        var plans = new ReportPage("renewalPage", "renewals", "Chứng từ gia hạn",
            await renewalsQuery.CountAsync(), Math.Clamp(renewalPageSize, 5, 100), renewalPage);
        var renewals = await renewalsQuery
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip(plans.Offset).Take(plans.Size)
            .ToListAsync();

        var totalPlanRev = await renewalsQuery
            .Where(r => r.Source == RenewalSources.DemoRenewal)
            .SumAsync(r => (decimal?)r.Amount) ?? 0m;
        var adminAdjustCount = await renewalsQuery
            .CountAsync(r => r.Source == RenewalSources.AdminAdjust);

        var latestRenewals = await db.ServiceRenewals.AsNoTracking()
            .Where(r => scopedIds.Contains(r.ParkingLotId))
            .GroupBy(r => r.ParkingLotId)
            .Select(g => g.OrderByDescending(x => x.Id).First())
            .ToListAsync();
        var latestByLot = latestRenewals.ToDictionary(r => r.ParkingLotId);

        var planStatuses = new List<PlanLedgerStatus>();
        foreach (var lot in scopedLots)
        {
            if (!latestByLot.TryGetValue(lot.Id, out var last))
            {
                planStatuses.Add(new PlanLedgerStatus(
                    lot.Id,
                    lot.Name,
                    lot.ServicePlanExpiresAt,
                    null,
                    "OPENING_BALANCE",
                    "Số dư hạn đầu kỳ trước khi triển khai sổ gia hạn (không tính doanh thu)"));
            }
            else if (Math.Abs((lot.ServicePlanExpiresAt - last.NewExpiresAt).TotalSeconds) >= 1)
            {
                planStatuses.Add(new PlanLedgerStatus(
                    lot.Id,
                    lot.Name,
                    lot.ServicePlanExpiresAt,
                    last.NewExpiresAt,
                    "MISMATCH",
                    $"Chênh hạn gói: hiện tại {lot.ServicePlanExpiresAt:dd/MM/yyyy HH:mm} khác chứng từ cuối {last.NewExpiresAt:dd/MM/yyyy HH:mm}"));
            }
            else
            {
                planStatuses.Add(new PlanLedgerStatus(
                    lot.Id,
                    lot.Name,
                    lot.ServicePlanExpiresAt,
                    last.NewExpiresAt,
                    "MATCHED",
                    $"Khớp chứng từ #{last.Id} ({SmartParking.Helpers.DisplayText.Label(last.Source)})"));
            }
        }

        return new BillingLedger(
            filterLotId,
            fromDate,
            toDate,
            totalTxCount,
            totalTxAmount,
            payments,
            plans,
            txPage,
            discrepancies,
            missingPaid?.Count ?? 0,
            missingPaid?.Sum ?? 0m,
            renewals,
            totalPlanRev,
            adminAdjustCount,
            planStatuses);
    }
}
