# 011 · Quản trị và nhật ký hệ thống

**Đã qua kiểm thử giai đoạn 1 · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Theo dõi ai đã thay đổi quyền, tình trạng bãi, cấu hình giá và các quyết định ngoại lệ.

[Kết quả và giới hạn hiện tại](../phase-1-report.md)

## Trước giai đoạn 1

Admin quản lý tài khoản, bãi và gói. Một phần thông tin vận hành nằm trong ParkingSessions.Note và thông báo tạm. Chưa có nhật ký dùng chung hoặc lịch sử đầy đủ.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Quản trị đúng đối tượng · P1

Quản trị viên cần kiểm tra bãi và người bị tác động trước khi khóa hoặc cấp lại.

- **FR-01** · Xác minh vai trò đích, liên hệ với bãi khi thao tác từ trang bãi và chặn tự khóa.
- **AC-01** · Tự khóa bị chặn. Từ chi tiết bãi A gửi người không liên quan thì không có thay đổi tài khoản.
- **AC-02** · Khóa đúng đối tượng thì trạng thái và sự kiện cùng được lưu. Màn hình không hiện mật khẩu.

### US2 · Truy vết · P1

Chủ bãi cần xem lịch sử thuộc bãi mình. Quản trị viên cần lọc theo thời gian, bãi và hành động.

- **FR-02** · Lịch sử chỉ đọc, lọc tại máy chủ và che dữ liệu nhận dạng.
- **AC-03** · Đổi giá bãi có sự kiện chứa giá trước và sau, tác nhân và giờ. Chủ khác không xem được.
- **AC-04** · Giao dịch bị hoàn tác không có sự kiện thành công. Tìm theo mã liên kết không làm lộ thông tin xác thực.

## Ngoại lệ

Chưa có tác nhân cho dữ liệu cũ thì đánh dấu lịch sử chưa xác định. Không gán ngược cho nhân viên hiện tại.

## Tiêu chí thành công

**SC-01** · Mọi thay đổi quan trọng được chọn kiểm thử có đúng một sự kiện thành công, đúng phạm vi và không chứa bí mật.

## Quyết định và giới hạn

Chưa xác định thời hạn giữ nhật ký. Không tự động xóa dữ liệu lịch sử trong giai đoạn đặc tả.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).
