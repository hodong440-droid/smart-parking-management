# 010 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phụ thuộc 003, 004 và 005. Cùng nguyên tắc gửi lặp của 008 nhưng khác đối tượng thu. Liên kết 011.

[`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Views/Admin/ServicePlans.cshtml`](../../Views/Admin/ServicePlans.cshtml) · [`Views/Owner/Billing.cshtml`](../../Views/Owner/Billing.cshtml) · [`Models/Entities.cs`](../../Models/Entities.cs)

## Thiết kế và dữ liệu

Đề xuất ServiceRenewals lưu mã yêu cầu duy nhất, bãi, gói, tên và giá tại lúc xác nhận, số kỳ, số tiền, hạn trước và sau, nguồn demo hoặc điều chỉnh quản trị, tác nhân, thời điểm và kết quả. Không dùng PaymentTransactions vốn cần SessionId.

Đọc gói đang mở. Hiển thị tổng tiền và hạn dự kiến. Xác nhận mô phỏng một lần trong cùng giao dịch với cập nhật hạn. Mốc tính là thời điểm lớn hơn giữa hạn cũ và hiện tại. Giữ quy ước 30 ngày là tháng lịch, gói khác dùng số ngày nhân số kỳ.

## Thứ tự triển khai

1. **US1** · Tạo sổ gia hạn qua Models/Entities.cs và Data/AppDbContext.cs, thay đổi RenewPlan ở Controllers/OwnerController.cs.
2. **US2** · Đồng bộ UpdateServicePlan và ExpireServicePlan trong Controllers/AdminController.cs, hiển thị nguồn ở Views/Admin/ServicePlans.cshtml và Views/Owner/Billing.cshtml.

## Kiểm tra nguyên tắc và phát hành

Hết hạn thuê bao không tự đóng lượt, xóa xe hoặc ngăn trả xe. Khi hạ hạn mức, giữ dữ liệu cũ và báo vượt hạn.

Mỗi thay đổi hạn sau triển khai truy được về đúng một chứng từ hoặc điều chỉnh, không tăng doanh thu phí xe.

D02 đã chốt gia hạn mô phỏng và đối soát. Chính sách giới hạn tính năng khi hết hạn vẫn cần chốt riêng.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 010 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
