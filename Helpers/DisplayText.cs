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
        "GATE" => "Tại cổng",
        _ => "Chưa xác định"
    };
}
