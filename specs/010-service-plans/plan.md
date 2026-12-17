# 010 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phụ thuộc 003, 004 và 005. Cùng nguyên tắc gửi lặp của 008 nhưng khác đối tượng thu. Liên kết 011.

[`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Views/Admin/ServicePlans.cshtml`](../../Views/Admin/ServicePlans.cshtml) · [`Views/Owner/Billing.cshtml`](../../Views/Owner/Billing.cshtml) · [`Models/Entities.cs`](../../Models/Entities.cs)

## Thiết kế và dữ liệu

ServiceRenewals lưu mã yêu cầu duy nhất, bãi, gói, tên và giá tại lúc xác nhận, số kỳ, số tiền, hạn trước và sau, nguồn demo hoặc điều chỉnh quản trị, tác nhân, thời điểm và kết quả. Không dùng PaymentTransactions vốn cần SessionId.

Đọc gói đang mở. Hiển thị tổng tiền và hạn dự kiến. Xác nhận mô phỏng một lần trong cùng giao dịch với cập nhật hạn. Mốc tính là thời điểm lớn hơn giữa hạn cũ và thời điểm phát hành báo giá. Giữ quy ước 30 ngày là tháng lịch, gói khác dùng số ngày nhân số kỳ.

## B01 · Giao dịch gia hạn

1. GET /Owner/RenewalPreview nhận lotId, packageId và periods từ 1 đến 24. Sau khi kiểm tra chủ bãi và gói đang mở, máy chủ tạo RequestId cùng báo giá bảo vệ bằng ASP.NET Core Data Protection. Phản hồi không lưu đệm.
2. POST /Owner/RenewPlan cần mã yêu cầu, quoteToken, đơn giá, bãi, gói, số kỳ và mã chống giả mạo. Trường months cũ giữ tên để tương thích biểu mẫu, giá trị là số kỳ. Trang mở trước khi nâng cấp phải tải lại để lấy báo giá mới.
3. Trong giao dịch Serializable, xác nhận lại quyền rồi tra RequestId duy nhất trước khi kiểm tra thời hạn báo giá mới. Với giao dịch mới, đối chiếu danh mục, giá, độ dài kỳ và hạn hiện hành. Ghi hạn và chứng từ cùng lúc. Chứng từ mới ghi mô tả kỳ tại lúc mua trong Reason, không suy diễn kỳ cũ từ danh mục hiện tại. Không cần đổi lược đồ.
4. Khi triển khai nhiều máy, cần dùng chung kho khóa Data Protection để đọc được báo giá từ máy khác. Khi mất khóa, yêu cầu xem lại sổ trước khi lập báo giá mới.

## Thứ tự triển khai

1. **US1** · Tạo sổ gia hạn qua Models/ServiceRenewal.cs và Data/AppDbContext.cs, thay đổi RenewPlan ở Controllers/OwnerController.cs.
2. **US2** · Đồng bộ UpdateServicePlan và ExpireServicePlan trong Controllers/AdminController.cs, hiển thị nguồn ở Views/Admin/ServicePlans.cshtml và Views/Owner/Billing.cshtml.

## Kiểm tra nguyên tắc và phát hành

Hết hạn thuê bao không tự đóng lượt, xóa xe hoặc ngăn trả xe. Khi hạ hạn mức, giữ dữ liệu cũ và báo vượt hạn.

Mỗi thay đổi hạn sau triển khai truy được về đúng một chứng từ hoặc điều chỉnh, không tăng doanh thu phí xe.

D02 đã chốt gia hạn mô phỏng và đối soát. Chính sách giới hạn tính năng khi hết hạn vẫn cần chốt riêng.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 010 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.

## B03 · Cảnh báo hạn mức

[PlanUsage](../../Services/PlanUsage.cs) tổng hợp số bãi cùng chủ và tài nguyên từng bãi bằng truy vấn chỉ đọc. Bãi thường dùng sức chứa cấu hình, bãi có sơ đồ đếm toàn bộ ô kể cả ô bảo trì. Làn và nhân viên tính theo thiết bị nhận diện và tài khoản đã gán, cùng cách đếm với chức năng thêm mới.

Quản trị viên xem số liệu tại thời điểm tải trang. Chủ bãi xem số liệu khi lấy báo giá. Cảnh báo có tính tư vấn, không khóa tài nguyên. Nếu có người thay đổi cấu hình đồng thời, tải lại để xem số liệu mới. Mã trạng thái trong SQL và giá trị biểu mẫu giữ nguyên.
