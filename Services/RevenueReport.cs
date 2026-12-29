using Microsoft.EntityFrameworkCore;
using SmartParking.Models;

namespace SmartParking.Services;

public record ReportLot(int Id, string Name);
public record FeeBucket(int LotId, int Slot, int Count, decimal Fees, decimal Credit);
public record DepositBalance(int LotId, decimal Opening, decimal Received, decimal Applied,
    decimal Refunded, decimal Forfeited, decimal Closing);
public record RevenueReport(string Period, DateTime Date, DateTime Start, DateTime End, int? LotId,
    List<ReportLot> Options, List<FeeBucket> Fees, List<DepositBalance> Deposits)
{
    public string Caption => Start.ToString(Period switch { "year"=>"yyyy", "month"=>"MM/yyyy", _=>"dd/MM/yyyy" });
    public int Slots => Period switch { "year"=>12, "month"=>(End-Start).Days, _=>24 };
    public string Label(int slot) => Period switch {
        "year" => $"Tháng {slot+1}", "month" => Start.AddDays(slot).ToString("dd/MM"), _ => $"{slot:00}:00"
    };
    public IEnumerable<ReportLot> Lots => Options.Where(l => LotId == null || l.Id == LotId);
    public IEnumerable<FeeBucket> Valid => Fees.Where(f => f.Slot >= 0);
    public DepositBalance Balance()
    {
        return new(0, Deposits.Sum(d=>d.Opening), Deposits.Sum(d=>d.Received), Deposits.Sum(d=>d.Applied),
            Deposits.Sum(d=>d.Refunded), Deposits.Sum(d=>d.Forfeited), Deposits.Sum(d=>d.Closing));
    }
}

public partial class ReportingService
{
    public async Task<RevenueReport?> RevenueAsync(IQueryable<ParkingLot> scope, int? lotId,
        string period, DateTime date, CancellationToken ct)
    {
        var options = await scope.OrderBy(l=>l.Name).ThenBy(l=>l.Id).Select(l=>new ReportLot(l.Id,l.Name)).ToListAsync(ct);
        if (lotId.HasValue && !options.Any(l=>l.Id==lotId)) return null;
        var ids = scope.Where(l=>lotId==null || l.Id==lotId).Select(l=>l.Id);
        var start = period switch {
            "year"=>new DateTime(date.Year,1,1), "month"=>new DateTime(date.Year,date.Month,1), _=>date.Date
        };
        var end = period switch { "year"=>start.AddYears(1), "month"=>start.AddMonths(1), _=>start.AddDays(1) };
        // PaidAt uses Vietnam wall time. Undated receipts have no reporting period.
        var fees = await db.PaymentTransactions.Where(t=>t.Status==PaymentStatuses.Completed &&
                ids.Contains(t.Session!.ParkingLotId) && (t.PaidAt==null || (t.PaidAt>=start && t.PaidAt<end)))
            .GroupBy(t=>new { Lot=t.Session!.ParkingLotId, Slot=t.PaidAt==null ? -1 :
                period=="year" ? t.PaidAt.Value.Month-1 : period=="month" ? t.PaidAt.Value.Day-1 : t.PaidAt.Value.Hour })
            .Select(g=>new FeeBucket(g.Key.Lot,g.Key.Slot,g.Count(),g.Sum(t=>t.Amount),
                g.Sum(t=>t.Method=="DEPOSIT" ? t.Amount : 0m))).ToListAsync(ct);

        var from = start.AddHours(-7);
        var until = end.AddHours(-7);
        var deposits = await db.Reservations.Where(r=>ids.Contains(r.ParkingLotId) && r.DepositPaidUtc<until &&
                (r.DepositResolvedUtc==null || r.DepositResolvedUtc>=from))
            .GroupBy(r=>r.ParkingLotId)
            .Select(g=>new DepositBalance(g.Key,
                g.Sum(r=>r.DepositPaidUtc<from ? r.DepositAmount : 0m),
                g.Sum(r=>r.DepositPaidUtc>=from ? r.DepositAmount : 0m),
                g.Sum(r=>r.DepositResolvedUtc<until ? r.DepositCredit : 0m),
                g.Sum(r=>r.DepositResolvedUtc<until ? r.DepositRefund : 0m),
                g.Sum(r=>r.DepositResolvedUtc<until && r.DepositStatus==Reservation.DepositForfeited ? r.DepositAmount : 0m),
                g.Sum(r=>r.DepositResolvedUtc==null || r.DepositResolvedUtc>=until ? r.DepositAmount : 0m)))
            .ToListAsync(ct);
        return new(period,date,start,end,lotId,options,fees,deposits);
    }
}
