# 003 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md)

[Bằng chứng kiểm thử giai đoạn 1](../phase-1-report.md)

## US1 · Đăng nhập đúng phạm vi

- [x] T001 [US1] Đối chiếu Program.cs và Controllers/AccountController.cs với ma trận vai trò. (FR-01)
- [x] T002 [US1] Thử cookie trước và sau khóa, đổi vai trò và đăng xuất. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 003.

## US2 · Đổi và cấp lại mật khẩu

- [x] T003 [US2] Thay cơ chế lưu trong Helpers/PasswordHelper.cs và luồng cấp lại trong Controllers/AdminController.cs, Controllers/OwnerController.cs. (FR-02)
- [x] T004 [US2] Dùng tài khoản thử cũ và mới, đối chiếu thông báo, cookie và quyền sau thay đổi. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 003.
