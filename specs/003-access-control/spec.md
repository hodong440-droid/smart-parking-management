# 003 · Tài khoản và phân quyền

**Đã qua kiểm thử giai đoạn 1 · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Khách đặt chỗ không cần tài khoản. Người vận hành đăng nhập và chỉ thấy dữ liệu thuộc trách nhiệm của mình.

[Kết quả và giới hạn hiện tại](../phase-1-report.md)

## Trước giai đoạn 1

Đã có cookie 12 giờ, kiểm tra lại tài khoản và vai trò khi nhận yêu cầu, hồ sơ và đăng xuất. PasswordHelper dùng SHA-256 với tiền tố chung. Một số màn hình cấp lại còn hiện mật khẩu. Chưa có cơ chế thu hồi mọi phiên sau đổi mật khẩu.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Đăng nhập đúng phạm vi · P1

Nhân viên cần vào đúng bãi mà không có quyền thay đổi cấu hình của chủ bãi.

- **FR-01** · Kiểm tra quyền tại máy chủ cho từng yêu cầu.
- **AC-01** · STAFF được phân bãi A đăng nhập đúng thì tới trang cổng A. Yêu cầu trang quản trị bị từ chối.
- **AC-02** · Khóa tài khoản khi đang đăng nhập thì yêu cầu nội bộ tiếp theo không đọc được dữ liệu.

### US2 · Đổi và cấp lại mật khẩu · P1

Người dùng tự sửa hồ sơ. Người quản lý chỉ được cấp lại đúng đối tượng.

- **FR-02** · Xác minh khi đổi mật khẩu, hủy phiên cũ khi đổi hoặc cấp lại.
- **AC-03** · Khi sửa tên, điện thoại, gửi kèm vai trò khác thì vai trò vẫn giữ nguyên.
- **AC-04** · Sau khi cấp lại, phiên cũ hết quyền và thông báo không chứa mật khẩu.

## Ngoại lệ

Khi thông tin đăng nhập sai, trả thông báo chung. Tài khoản chưa phân bãi không được thao tác tại cổng.

## Tiêu chí thành công

**SC-01** · Mọi ca sai vai trò trong ma trận đều bị chặn trước khi ghi. Dữ liệu người dùng cũ vẫn đăng nhập được sau chuyển đổi hợp lệ.

## Quyết định và giới hạn

Giữ ba vai trò nội bộ. Chưa mở đăng ký công khai cho chủ bãi.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).
