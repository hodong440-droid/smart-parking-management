# 011 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md)

[Bằng chứng kiểm thử giai đoạn 1](../phase-1-report.md)

## US1 · Quản trị đúng đối tượng

- [x] T001 [US1] Rà ToggleUserFromLot và ResetOwnerPassword ở Controllers/AdminController.cs, liên kết chính sách 003. (FR-01)
- [x] T002 [US1] Thử sai đối tượng và đúng đối tượng, đối chiếu sự kiện với thay đổi dữ liệu. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 011.

## US2 · Truy vết

- [x] T003 [US2] Thiết kế AuditEvents trong Data/AppDbContext.cs và dịch vụ ghi sự kiện dùng chung, bổ sung trang lọc ở Views/Admin và Views/Owner. (FR-02)
- [x] T004 [US2] Kiểm tra quyền lọc, dữ liệu nhạy cảm và tình huống giao dịch bị hoàn tác. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 011.
