using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace SmartParking.Models;

public sealed class AuditPage
{
    public int? LotId { get; set; }
    public string? ActionCode { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? Correlation { get; set; }
    public int Page { get; set; } = 1;
    public const int PageSize = 25;
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    [BindNever] public int Total { get; set; }
    [BindNever] public Dictionary<int, string> Lots { get; set; } = [];
    [BindNever] public List<string> Actions { get; set; } = [];
    [BindNever] public List<AuditEvent> Rows { get; set; } = [];

    private static readonly TimeZoneInfo Vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
    public static DateTime StartUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Vietnam);
    public static DateTime LocalTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Vietnam);

    public static string Label(string code) => code switch
    {
        "User.Lock" => "Khóa tài khoản", "User.Unlock" => "Mở khóa tài khoản",
        "User.Create" => "Tạo tài khoản", "User.Profile" => "Sửa hồ sơ",
        "User.Assign" => "Phân công", "User.Role" => "Đổi vai trò",
        "User.Password" => "Đổi mật khẩu", "User.Reset" => "Cấp lại mật khẩu",
        "User.Upgrade" => "Nâng cấp đăng nhập", "Lot.Price" => "Đổi giá",
        "Lot.Status" => "Trạng thái bãi", "Lot.Plan" => "Gói của bãi",
        "Lot.Activate" => "Đưa bãi vào sử dụng",
        "Lot.Create" => "Đăng ký bãi", "Lot.Edit" => "Cấu hình bãi",
        "Slot.Status" => "Tình trạng ô", "Package.Edit" => "Gói dịch vụ",
        "Device.Edit" => "Thiết bị", "Hold.Release" => "Trả suất",
        "Session.Review" => "Kiểm tra lượt", "Session.Note" => "Điều chỉnh lượt",
        _ => code
    };
}
