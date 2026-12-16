# 011 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Áp dụng cho 003–010 và 012. Phân quyền theo bãi trước khi đọc lịch sử.

[`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Controllers/StaffController.cs`](../../Controllers/StaffController.cs) · [`Data/AppDbContext.cs`](../../Data/AppDbContext.cs)

## Thiết kế và dữ liệu

Đề xuất AuditEvents có Id, thời điểm UTC, tác nhân hoặc hệ thống, vai trò lúc ghi, bãi nếu có, hành động, loại và mã đối tượng, lý do, kết quả, mã liên kết và phần thay đổi đã lọc. Chỉ lưu trường cho phép.

Với thay đổi quan trọng, ghi sự kiện thành công trong giao dịch nghiệp vụ. Yêu cầu bị từ chối chỉ ghi thông tin tối thiểu ở kênh riêng. Không đưa khóa, OTP, mã QR, mật khẩu, ảnh hay toàn bộ nội dung biểu mẫu vào log.

## Thứ tự triển khai

1. **US1** · Rà ToggleUserFromLot và ResetOwnerPassword ở Controllers/AdminController.cs, liên kết chính sách 003.
2. **US2** · Thiết kế AuditEvents trong Data/AppDbContext.cs và dịch vụ ghi sự kiện dùng chung, bổ sung trang lọc ở Views/Admin và Views/Owner.

## Kiểm tra nguyên tắc và phát hành

Chưa có tác nhân cho dữ liệu cũ thì đánh dấu lịch sử chưa xác định. Không gán ngược cho nhân viên hiện tại.

Mọi thay đổi quan trọng được chọn kiểm thử có đúng một sự kiện thành công, đúng phạm vi và không chứa bí mật.

Chưa xác định thời hạn giữ nhật ký. Không tự động xóa dữ liệu lịch sử trong giai đoạn đặc tả.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 011 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
