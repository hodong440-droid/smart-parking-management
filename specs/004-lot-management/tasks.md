# 004 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Đăng ký và duyệt

- [x] T001 [US1] Kiểm tra các chuyển tiếp tại Controllers/AdminController.cs và Controllers/OwnerController.cs, hiển thị lý do ở Views/Owner/Infrastructure.cshtml. (FR-01)
- [x] T002 [US1] Thử bãi thường, bãi sơ đồ sai và đường đi PENDING → REJECTED → PENDING → APPROVED. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 004.

## US2 · Tạm khóa an toàn

- [x] T003 [US2] Dùng cùng giao dịch ở Controllers/AdminController.cs và Services/ParkingOperations.cs, liên kết xử lý 012. (FR-02)
- [x] T004 [US2] Thử khóa đồng thời với đặt và kiểm tra màn hình cổng, mã khách, số suất trước và sau xử lý. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 004.

## Giai đoạn A · Bổ sung ngoài 59 task ban đầu

- [x] A1 · Kiểm tra biểu mẫu, giờ, đơn giá và xác nhận miễn phí.
- [x] A2 · Bảo vệ suất đã giữ khi đổi giờ và hoàn tất xe đến sát giờ đóng. Xem [biên bản](../phase-a.md).
