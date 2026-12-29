using SmartParking.Models;

namespace SmartParking.Services;

public record FeeBreakdown(
    int PricingVersion,
    decimal PricePerUnit,
    int UnitMinutes,
    int GraceMinutes,
    decimal? MaxDailyPrice,
    int ExitWindowMinutes,
    decimal TotalFee,
    decimal RemainingDue);

public class PricingService
{
    public const int MaxStayMinutes = 1440;
    public const int DefaultStayMinutes = 60;
    public const int QuoteMinutes = 5;
    public static bool ValidStay(int minutes) => minutes is >= 1 and <= MaxStayMinutes;
    public const int LegacyVersion = 0;
    public decimal EntryFee(ParkingLot lot) =>
        CalculateD01Fee(DateTime.UnixEpoch, DateTime.UnixEpoch.AddTicks(1),
            lot.PricePerUnit, lot.UnitMinutes, lot.GraceMinutes, lot.MaxDailyPrice);
    public decimal EstimateStay(ParkingLot lot, int minutes)
    {
        if (!ValidStay(minutes)) throw new ParkingRule($"Nhập từ 1 đến {MaxStayMinutes} phút.");
        return CalculateD01Fee(DateTime.UnixEpoch, DateTime.UnixEpoch.AddMinutes(minutes),
            lot.PricePerUnit, lot.UnitMinutes, lot.GraceMinutes, lot.MaxDailyPrice);
    }
    public const int CurrentVersion = 1; // D01: trừ miễn một lần ở đầu lượt, chia chu kỳ 24h từ lúc vào

    public static DateTime CalculateRenewedExpiry(DateTime currentExpiry, DateTime now, int durationDays, int periods)
    {
        if (periods is < 1 or > 60 || durationDays is < 1 or > 3650)
            throw new ParkingRule("Số kỳ hoặc độ dài kỳ không hợp lệ.");
        var baseDate = currentExpiry > now ? currentExpiry : now;
        try
        {
            return durationDays == 30 ? baseDate.AddMonths(periods) : baseDate.AddDays(periods * durationDays);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ParkingRule("Hạn mới vượt phạm vi ngày cho phép.");
        }
    }

    public static string PeriodLabel(int durationDays, int periods = 1) =>
        durationDays == 30 ? $"{periods} tháng lịch" : $"{periods} kỳ × {durationDays} ngày";

    public decimal CalculateD01Fee(DateTime checkInAt, DateTime atTime, decimal pricePerUnit, int unitMinutes, int graceMinutes, decimal? maxDailyPrice)
    {
        var elapsedTicks = (atTime - checkInAt).Ticks;
        var graceTicks = TimeSpan.FromMinutes(Math.Max(0, graceMinutes)).Ticks;
        if (elapsedTicks <= graceTicks) return 0m;

        var unitTicks = TimeSpan.FromMinutes(Math.Max(1, unitMinutes)).Ticks;
        var dayTicks = TimeSpan.FromHours(24).Ticks;
        var cap = maxDailyPrice is > 0 ? maxDailyPrice.Value : (decimal?)null;

        decimal CycleFee(long billableTicks)
        {
            if (billableTicks <= 0) return 0m;
            var units = (billableTicks + unitTicks - 1) / unitTicks;
            var raw = units * pricePerUnit;
            return cap.HasValue ? Math.Min(raw, cap.Value) : raw;
        }

        // Chu kỳ 24h đầu tiên từ lúc vào: chỉ trừ thời gian miễn ở đầu lượt.
        var firstCycleTicks = Math.Min(elapsedTicks, dayTicks);
        var leftoverGrace = Math.Max(0L, graceTicks - firstCycleTicks);
        var total = CycleFee(Math.Max(0L, firstCycleTicks - graceTicks));

        var remaining = elapsedTicks - firstCycleTicks;
        if (remaining <= 0) return total;

        if (leftoverGrace > 0)
        {
            remaining = Math.Max(0L, remaining - leftoverGrace);
            if (remaining <= 0) return total;
        }

        var fullDays = remaining / dayTicks;
        if (fullDays > 0)
            total += fullDays * CycleFee(dayTicks);

        var tailTicks = remaining % dayTicks;
        if (tailTicks > 0)
            total += CycleFee(tailTicks);

        return total;
    }

    public decimal CalculateLegacyFee(DateTime checkInAt, DateTime atTime, decimal pricePerUnit, int unitMinutes, int graceMinutes, decimal? maxDailyPrice)
    {
        var elapsed = atTime - checkInAt;
        if (elapsed.TotalMinutes <= graceMinutes)
            return 0m;

        var totalMinutes = elapsed.TotalMinutes;
        var safeUnit = Math.Max(1, unitMinutes);

        if (maxDailyPrice.HasValue && maxDailyPrice.Value > 0)
        {
            const double minutesPerDay = 1440.0;
            var fullDays = (int)(totalMinutes / minutesPerDay);
            var remainingMinutes = totalMinutes - (fullDays * minutesPerDay);
            var remainingUnits = remainingMinutes > 0 ? (int)Math.Ceiling(remainingMinutes / safeUnit) : 0;
            var remainingFee = Math.Min(remainingUnits * pricePerUnit, maxDailyPrice.Value);

            var daily = Math.Min(Math.Ceiling(1440m / safeUnit) * pricePerUnit, maxDailyPrice.Value);
            return (fullDays * daily) + remainingFee;
        }

        var units = Math.Max(1, (int)Math.Ceiling(totalMinutes / safeUnit));
        return units * pricePerUnit;
    }

    public decimal CalculateTotalFee(DateTime checkInAt, DateTime atTime, ParkingLot lot, int version = CurrentVersion) =>
        version >= CurrentVersion
            ? CalculateD01Fee(checkInAt, atTime, lot.PricePerUnit, lot.UnitMinutes, lot.GraceMinutes, lot.MaxDailyPrice)
            : CalculateLegacyFee(checkInAt, atTime, lot.PricePerUnit, lot.UnitMinutes, lot.GraceMinutes, lot.MaxDailyPrice);

    public FeeBreakdown Describe(ParkingSession session, ParkingLot lot, DateTime now)
    {
        var version = session.PricingVersion;
        var price = session.AppliedPricePerUnit ?? lot.PricePerUnit;
        var unit = session.AppliedUnitMinutes ?? lot.UnitMinutes;
        var grace = session.AppliedGraceMinutes ?? lot.GraceMinutes;
        var cap = version >= CurrentVersion ? session.AppliedMaxDailyPrice : (session.AppliedMaxDailyPrice ?? lot.MaxDailyPrice);
        var exitWin = session.AppliedExitWindowMinutes ?? lot.ExitWindowMinutes;

        var totalFee = version >= CurrentVersion
            ? CalculateD01Fee(session.CheckInAt, now, price, unit, grace, cap)
            : CalculateLegacyFee(session.CheckInAt, now, price, unit, grace, cap);

        decimal due;
        if (session.QuotedAmount.HasValue && session.QuoteExpiresAt.HasValue && session.QuoteExpiresAt.Value > now)
            due = session.QuotedAmount.Value;
        else
            due = Math.Max(0m, totalFee - session.AmountPaid);

        return new FeeBreakdown(version, price, unit, grace, cap, exitWin, totalFee, due);
    }

    public decimal CalculateRemainingDue(ParkingSession session, ParkingLot lot, DateTime now) =>
        Describe(session, lot, now).RemainingDue;

    public bool IsWithinExitWindow(ParkingSession session, ParkingLot lot, DateTime now)
    {
        if (session.Status != SessionStatuses.Paid || !session.PaidAt.HasValue)
            return false;

        var exitWin = session.AppliedExitWindowMinutes ?? lot.ExitWindowMinutes;
        return (now - session.PaidAt.Value).TotalMinutes <= exitWin;
    }
}
