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

public class ReportingService(AppDbContext db)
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

        var missingPaid = await completedQuery
            .Where(t => !t.PaidAt.HasValue)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Sum = g.Sum(x => x.Amount) })
            .FirstOrDefaultAsync();

        var validQuery = completedQuery.Where(t => t.PaidAt.HasValue);

        var totalVerified = await validQuery.SumAsync(t => (decimal?)t.Amount) ?? 0m;
        var todayRev = await validQuery
            .Where(t => t.PaidAt!.Value >= today && t.PaidAt.Value < today.AddDays(1))
            .SumAsync(t => (decimal?)t.Amount) ?? 0m;
        var monthRev = await validQuery
            .Where(t => t.PaidAt!.Value >= monthStart && t.PaidAt.Value < nextMonth)
            .SumAsync(t => (decimal?)t.Amount) ?? 0m;

        var minRecent = morningWin.Start < last7Start ? morningWin.Start : last7Start;
        var maxRecent = nightWin.End > today.AddDays(1) ? nightWin.End : today.AddDays(1);
        var recentTxs = await validQuery
            .Where(t => t.PaidAt!.Value >= minRecent && t.PaidAt.Value < maxRecent)
            .Select(t => new { PaidAt = t.PaidAt!.Value, t.Amount })
            .ToListAsync();

        var morningRev = recentTxs.Where(t => morningWin.Contains(t.PaidAt)).Sum(t => t.Amount);
        var afternoonRev = recentTxs.Where(t => afternoonWin.Contains(t.PaidAt)).Sum(t => t.Amount);
        var nightRev = recentTxs.Where(t => nightWin.Contains(t.PaidAt)).Sum(t => t.Amount);

        var days = Enumerable.Range(0, 7).Select(i => last7Start.AddDays(i)).ToList();
        var labels = days.Select(d => d.ToString("dd/MM")).ToList();
        var values = days.Select(d => recentTxs.Where(t => t.PaidAt >= d && t.PaidAt < d.AddDays(1)).Sum(t => t.Amount)).ToList();

        return new RevenueSummary(
            todayRev,
            monthRev,
            totalVerified,
            morningRev,
            afternoonRev,
            nightRev,
            missingPaid?.Count ?? 0,
            missingPaid?.Sum ?? 0m,
            labels,
            values);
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

        var totalTxCount = await validTxQuery.CountAsync();
        var totalTxAmount = await validTxQuery.SumAsync(t => (decimal?)t.Amount) ?? 0m;
        var payments = new ReportPage("page", "payments", "Thu phí gửi xe", totalTxCount, Math.Clamp(pageSize, 5, 100), page);

        var txPage = await validTxQuery
            .OrderByDescending(t => t.PaidAt)
            .ThenByDescending(t => t.Id)
            .Skip(payments.Offset).Take(payments.Size)
            .ToListAsync();

        // Đối soát toàn lịch sử theo từng lượt trong phạm vi đã chọn: phát hiện lượt thiếu chứng từ hoặc lệch tổng.
        var sessionSums = await db.ParkingSessions.AsNoTracking()
            .Where(s => scopedIds.Contains(s.ParkingLotId) && (s.AmountPaid > 0 || s.Transactions.Any(t => t.Status == PaymentStatuses.Completed)))
            .Select(s => new
            {
                s.Id,
                s.ParkingLotId,
                LotName = s.ParkingLot!.Name,
                s.LicensePlateNormalized,
                s.Status,
                s.AmountPaid,
                VerifiedSum = s.Transactions
                    .Where(t => t.Status == PaymentStatuses.Completed && t.PaidAt.HasValue)
                    .Sum(t => (decimal?)t.Amount) ?? 0m
            })
            .Where(x => x.AmountPaid != x.VerifiedSum)
            .OrderByDescending(x => x.Id)
            .ToListAsync();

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
