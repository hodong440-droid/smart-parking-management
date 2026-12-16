# 004 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phụ thuộc 001 và 003. Liên quan đến giữ chỗ 002, cổng 006, giá 008, nhật ký 011 và sự cố 012.

[`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Views/Owner/Infrastructure.cshtml`](../../Views/Owner/Infrastructure.cshtml) · [`Services/ParkingOperations.cs`](../../Services/ParkingOperations.cs)

## Thiết kế và dữ liệu

ParkingLots có OwnerId, tọa độ, giá, giờ, chế độ và trạng thái. Đề xuất ghi lý do và người đổi trạng thái qua 011. Thiết bị thuộc đúng bãi. Giữ bản đồ cũ nếu nhập lỗi.

Chỉ cho PENDING sang APPROVED hoặc REJECTED. Hồ sơ sửa sau từ chối quay lại PENDING. Chuyển APPROVED sang SUSPENDED và mở lại sau kiểm tra. Đồng bộ thay đổi trạng thái với giao dịch giữ chỗ và nhận xe.

## Thứ tự triển khai

1. **US1** · Kiểm tra các chuyển tiếp tại Controllers/AdminController.cs và Controllers/OwnerController.cs, hiển thị lý do ở Views/Owner/Infrastructure.cshtml.
2. **US2** · Dùng cùng giao dịch ở Controllers/AdminController.cs và Services/ParkingOperations.cs, liên kết xử lý 012.

## Kiểm tra nguyên tắc và phát hành

Không tự hủy hàng loạt khi tạm khóa. Suất HELD vẫn theo hạn gốc, ARRIVED cần đối chiếu. Khi mở lại, xác minh sức chứa và vị trí trước khi nhận.

Không phát sinh lượt vào hoặc suất mới sau thời điểm khóa có hiệu lực. Mọi lượt đang gửi có thể hoàn tất theo quy tắc phí.

Theo quyết định D03. Cách báo khách qua SMS nằm ngoài demo.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 004 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.

## Giai đoạn A · 16/12/2026

Dùng [LotTerms](../../Services/LotTerms.cs) cho hai biểu mẫu và kiểm tra giá khi duyệt. [Availability](../../Services/Availability.cs) xử lý thời gian địa phương của máy chủ và so với hạn UTC. Kiểm tra xung đột trong ParkingOperations.Write. Xem [kết quả và điều kiện thử](../phase-a.md).
