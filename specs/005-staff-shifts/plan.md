# 005 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phụ thuộc 003, 004. Liên quan 006, 009, 010 và 011.

[`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Controllers/StaffController.cs`](../../Controllers/StaffController.cs) · [`Views/Owner/Staff.cshtml`](../../Views/Owner/Staff.cshtml) · [`Models/Entities.cs`](../../Models/Entities.cs)

## Thiết kế và dữ liệu

Giữ Users làm phân công hiện tại. Nếu cần lịch sử, đề xuất StaffAssignments lưu nhân viên, bãi, bắt đầu, kết thúc, người phân công. Ghi tác nhân thực hiện ở 011, không suy từ tên ca.

Dùng ba khung 06–14, 14–22 và 22–06 theo giờ Việt Nam. Đầu ca tính vào, cuối ca chuyển sang ca sau. Đối chiếu chính chủ của bãi cũ và mới khi chuyển.

## Thứ tự triển khai

1. **US1** · Đối chiếu CreateStaff và UpdateStaff trong Controllers/OwnerController.cs, kiểm tra lại bãi tại Controllers/StaffController.cs.
2. **US2** · Bổ sung tổng hợp theo bãi trong Views/Staff/Index.cshtml và tách nhãn ca khỏi thống kê trong Controllers/OwnerController.cs.

## Kiểm tra nguyên tắc và phát hành

Khi đổi ca trong lúc có xe đến, giữ nguyên trạng thái ARRIVED và đọc lại quyền hiện tại trước khi ghi.

Không có thao tác liên bãi sau chuyển và mỗi thời điểm chỉ thuộc một khung ca.

Đề xuất ca dùng cho phân công và báo cáo. Chưa áp dụng khóa đăng nhập ngoài giờ, chấm công hay tính lương.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 005 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.

## Bổ sung ngày 16/12/2026

Nhân viên xem ba mốc giao ca gần nhất của bãi mình. Xe vào trước mốc, chưa ra hoặc ra sau mốc được tính bàn giao, kể cả đã trả phí còn trong bãi. Xe ra đúng mốc được loại. Dựng lại từ giờ vào và ra, không ghi thêm lượt. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
