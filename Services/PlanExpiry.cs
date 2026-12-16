namespace SmartParking.Services;

// The existing ServicePlanExpiresAt column stores local business time.
public record PlanExpiry(bool Expired, bool Soon, string Label)
{
    public static DateTime VietnamTime(DateTimeOffset instant) =>
        instant.ToOffset(TimeSpan.FromHours(7)).DateTime;

    public static DateTime Now => VietnamTime(DateTimeOffset.UtcNow);

    public static PlanExpiry At(DateTime expires, DateTime now)
    {
        var remaining = expires - now;
        if (remaining <= TimeSpan.Zero) return new(true, false, "Hết hạn");
        var label = remaining.TotalDays >= 1
            ? $"Còn {Math.Ceiling(remaining.TotalDays)} ngày"
            : remaining.TotalMinutes < 1 ? "Còn dưới 1 phút"
            : remaining.Hours > 0 ? $"Còn {remaining.Hours} giờ {remaining.Minutes} phút"
            : $"Còn {remaining.Minutes} phút";
        return new(false, remaining.TotalDays <= 7, label);
    }
}
