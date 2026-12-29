namespace SmartParking.Helpers;

public static class DisplayText
{
    public static string Label(string? code) => code switch
    {
        "PENDING" => "Chờ duyệt",
        "APPROVED" => "Đã duyệt",
        "REJECTED" => "Đã từ chối",
        "SUSPENDED" => "Tạm khóa",
        "PARKING" => "Đang đỗ",
        "PAID" => "Đã trả phí · Chờ ra",
        "COMPLETED" => "Hoàn tất",
        "FAILED" => "Thất bại",
        "EXPIRED" => "Hết hạn",
        "CANCELLED" => "Đã hủy",
        "ONLINE" => "Trực tuyến",
        "OFFLINE" => "Mất kết nối",
        "MAINTENANCE" => "Bảo trì",
        "CAMERA_ANPR" => "Camera đọc biển số",
        "BARRIER" => "Barie",
        "SENSOR" => "Cảm biến",
        "HELD" => "Đang giữ chỗ",
        "ARRIVED" => "Đã đến",
        "USED" => "Đã sử dụng",
        "HOLD_SUSPENDED" => "Suất giữ tại bãi tạm khóa",
        "ARRIVED_OVERDUE" => "Quá hạn sau khi đến",
        "STALE_SESSION" => "Lượt gửi kéo dài",
        "CAPACITY_MISMATCH" => "Chênh lệch sức chứa",
        "GATE_DISPUTE" => "Tranh chấp tại cổng",
        "OPEN" => "Mới tiếp nhận",
        "IN_PROGRESS" => "Đang xử lý",
        "RESOLVED" => "Đã giải quyết",
        "ADMIN" => "Quản trị viên",
        "OWNER" => "Chủ bãi",
        "STAFF" => "Nhân viên",
        "ADMIN_ADJUST" => "Quản trị viên điều chỉnh",
        "DEMO_RENEWAL" => "Gia hạn mô phỏng",
        "CASH" => "Tiền mặt",
        "TRANSFER" => "Chuyển khoản",
        "DEPOSIT" => "Cọc đối trừ",
        "GATE" => "Tại cổng",
        _ => "Chưa xác định"
    };

    public static string LotImage(int id, string? name, bool usesMap = false, bool outdoorSingleLevel = false)
    {
        if (outdoorSingleLevel) return "/images/parking-open.jpg";
        var text = (name ?? string.Empty).ToLowerInvariant();
        if (text.Contains("quảng trường") || text.Contains("quang truong") || id == 3)
            return "/images/lot_quang_truong_vinh.jpg";
        if (text.Contains("vincom") || id == 2)
            return "/images/lot_vincom_vinh.jpg";
        if (text.Contains("trung tâm") || text.Contains("trung tam") || id == 1)
            return "/images/lot_trung_tam_vinh.jpg";
        return usesMap ? "/images/garage.jpg" : "/images/parking-open.jpg";
    }

    public static string BadgeClass(string? code) => code switch
    {
        "APPROVED" or "ONLINE" or "COMPLETED" or "AVAILABLE" or "MATCHED" or "RESOLVED" => "sp-badge sp-badge-ok",
        "PENDING" or "MAINTENANCE" or "PAID" or "HELD" or "ARRIVED" or "IN_PROGRESS" => "sp-badge sp-badge-warn",
        "REJECTED" or "SUSPENDED" or "OFFLINE" or "FAILED" or "EXPIRED" or "CANCELLED" or "OCCUPIED" or "MISMATCH" or "OPEN" => "sp-badge sp-badge-err",
        _ => "sp-badge sp-badge-neutral"
    };
}
