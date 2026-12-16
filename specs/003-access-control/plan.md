# 003 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Áp dụng cho 004–012. Khách dùng mã và OTP theo 002. Quản lý nhân sự thuộc 005.

[`Program.cs`](../../Program.cs) · [`Controllers/AccountController.cs`](../../Controllers/AccountController.cs) · [`Helpers/PasswordHelper.cs`](../../Helpers/PasswordHelper.cs) · [`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs)

## Thiết kế và dữ liệu

Users.Email duy nhất. Dùng vai trò và trạng thái hiện hành trong SQL. Đề xuất bổ sung phiên bản xác thực trên Users để thu hồi cookie cũ. Kiểm tra độ dài PasswordHash trước khi đổi định dạng.

Đăng nhập qua Account/Login. Chuyển hướng nội bộ theo vai trò. Chuyển dần sang PasswordHasher của ASP.NET Core khi xác thực thành công với định dạng cũ. Không lưu mật khẩu rõ trong thông báo, lịch sử hoặc nhật ký.

## Thứ tự triển khai

1. **US1** · Đối chiếu Program.cs và Controllers/AccountController.cs với ma trận vai trò.
2. **US2** · Thay cơ chế lưu trong Helpers/PasswordHelper.cs và luồng cấp lại trong Controllers/AdminController.cs, Controllers/OwnerController.cs.

## Kiểm tra nguyên tắc và phát hành

Khi thông tin đăng nhập sai, trả thông báo chung. Tài khoản chưa phân bãi không được thao tác tại cổng.

Mọi ca sai vai trò trong ma trận đều bị chặn trước khi ghi. Dữ liệu người dùng cũ vẫn đăng nhập được sau chuyển đổi hợp lệ.

Giữ ba vai trò nội bộ. Chưa mở đăng ký công khai cho chủ bãi.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 003 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
