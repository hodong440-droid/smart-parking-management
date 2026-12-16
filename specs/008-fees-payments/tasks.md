# 008 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Xem phí minh bạch

- [x] T001 [US1] Viết ca biên trước trong tests/Rules/Program.cs, bổ sung dữ liệu ở Models/Entities.cs rồi cập nhật Services/PricingService.cs và màn hình tra phí. (FR-01)
- [x] T002 [US1] So sánh giá tại cổng, màn hình khách và báo giá với bảng ví dụ D01, thêm lượt cũ. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 008.

## US2 · Thanh toán mô phỏng và đối soát

- [x] T003 [US2] Bổ sung phân loại nguồn và đối chiếu theo SessionId ở Controllers/ApiController.cs, Controllers/OwnerController.cs và Views/Owner/Billing.cshtml. (FR-02)
- [x] T004 [US2] Thử nhấn hai lần, báo giá hết hạn, thiếu giao dịch, trả bổ sung và qua thời hạn ra. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 008.
