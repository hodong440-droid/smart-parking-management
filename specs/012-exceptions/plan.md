# 012 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phối hợp 002, 004, 006, 007, 008 và 011. Tách sự cố cổng khỏi đối soát tiền.

[`Services/StaleSessionCleanupService.cs`](../../Services/StaleSessionCleanupService.cs) · [`Services/ParkingOperations.cs`](../../Services/ParkingOperations.cs) · [`Services/RuleFilter.cs`](../../Services/RuleFilter.cs) · [`Views/Staff/_Gate.cshtml`](../../Views/Staff/_Gate.cshtml) · [`Controllers/BookingController.cs`](../../Controllers/BookingController.cs)

## Thiết kế và dữ liệu

Đề xuất Incidents có bãi, loại, đối tượng liên quan, mô tả tối thiểu, trạng thái, người tiếp nhận, người xử lý, thời điểm và kết luận. Dùng khóa chống mở trùng cho một sự cố đang xử lý. Liên kết 011.

Mở sự cố, chuyển sang đang kiểm tra rồi kết thúc có lý do. Đọc lại trạng thái trong giao dịch trước khi kết luận. Tránh lưu số suất thủ công. Cập nhật từ chứng cứ lượt và trạng thái ô.

## Thứ tự triển khai

1. **US1** · Bổ sung thao tác giải quyết theo bãi trong Services/ParkingOperations.cs và Views/Staff/_Gate.cshtml, ghi lịch sử 011.
2. **US2** · Kiểm tra Services/StaleSessionCleanupService.cs, Controllers/BookingController.cs và Services/RuleFilter.cs, bổ sung màn hình đối chiếu giao dịch.

## Kiểm tra nguyên tắc và phát hành

Nếu xe có thể đã vào nhưng thiếu lượt, giữ suất, báo chủ bãi đối chiếu. Không xác nhận xe chưa vào chỉ để tăng số trống. Không cho nhân viên tự tạo chứng từ thu bù.

Mỗi ngoại lệ có một kết luận có thể truy vết hoặc còn hiển thị chờ xử lý. Không có lượt tự đóng chỉ vì quá giờ.

Áp dụng D03. Theo D05, khách thiếu SĐT hoặc mất quyền truy cập số đã liên kết cần đối chiếu và thanh toán tại cổng. Không cấp lại mã lượt.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 012 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
