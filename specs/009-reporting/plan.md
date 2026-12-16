# 009 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Đọc từ 001 và 008. Tách 010 khỏi tiền đỗ xe. Áp dụng phạm vi 003, 005.

[`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Controllers/StaffController.cs`](../../Controllers/StaffController.cs) · [`Views/Owner/Index.cshtml`](../../Views/Owner/Index.cshtml) · [`Views/Admin/Index.cshtml`](../../Views/Admin/Index.cshtml)

## Thiết kế và dữ liệu

Đếm lượt theo CheckInAt, xe đang trong bãi theo PARKING và PAID, tiền theo từng PaymentTransactions.COMPLETED có PaidAt. Lọc [đầu kỳ, đầu kỳ sau) giờ Việt Nam. Giữ riêng các khoản chưa có chứng từ.

Tạo dịch vụ tổng hợp thống nhất. Lọc quyền trước khi nhóm theo bãi, ngày và ca. Tính toàn bộ dữ liệu phù hợp rồi phân trang chi tiết. Đối soát theo lượt trên toàn lịch sử, không so tổng lượt nhiều ngày với một ngày riêng.

## Thứ tự triển khai

1. **US1** · Dùng Services/Availability.cs và bổ sung dịch vụ tổng hợp dùng chung cho Controllers/OwnerController.cs và Controllers/AdminController.cs.
2. **US2** · Đổi truy vấn tiền ở Controllers/OwnerController.cs, Controllers/AdminController.cs và Controllers/StaffController.cs, liên kết danh sách trong Views/Owner/Billing.cshtml.

## Kiểm tra nguyên tắc và phát hành

Kỳ rỗng hiển thị 0 và điều kiện lọc. Giao dịch COMPLETED thiếu ngày trả phải được tách ra để kiểm tra. Không âm thầm gán vào ngày hiện tại.

Tổng các bãi cùng phạm vi, cùng kỳ và cùng nguồn khớp tổng chi tiết đến đồng. Không trùng khoản thu giữa các ca.

Báo cáo phục vụ đối soát mô phỏng. Xuất bảng tính và chia sẻ ra bên ngoài chưa được chốt.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 009 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
