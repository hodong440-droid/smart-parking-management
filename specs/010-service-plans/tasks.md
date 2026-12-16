# 010 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Xem và gia hạn

- [x] T001 [US1] Tạo sổ gia hạn qua Models/ServiceRenewal.cs và Data/AppDbContext.cs, thay đổi RenewPlan ở Controllers/OwnerController.cs. (FR-01)
- [x] T002 [US1] Thử hạn còn, hết hạn, cuối tháng, hai lần bấm và gói vừa bị ẩn. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 010.

## US2 · Đối soát gói

- [x] T003 [US2] Đồng bộ UpdateServicePlan và ExpireServicePlan trong Controllers/AdminController.cs, hiển thị nguồn ở Views/Admin/ServicePlans.cshtml và Views/Owner/Billing.cshtml. (FR-02)
- [x] T004 [US2] Kiểm tra chỉnh hạn, gia hạn cùng bãi, đối chiếu người thao tác và tổng tiền độc lập với báo cáo 009. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 010.
