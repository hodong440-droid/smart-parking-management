# 004 · Đăng ký và quản lý bãi

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Chủ bãi đăng ký và cập nhật hạ tầng. Quản trị viên duyệt hoặc tạm ngừng tiếp nhận xe.

## Hiện trạng đã đối chiếu

Bãi thường và bãi có sơ đồ có quy trình duyệt, từ chối, gửi lại và tạm khóa. Khi khóa, dừng nhận mới, xử lý suất còn lại qua hàng đợi và tiếp tục cho xe ra.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Đăng ký và duyệt · P1

Chủ bãi cần đưa bãi đúng vị trí lên bản đồ sau khi được xét duyệt.

- **FR-01** · Kiểm tra tên, địa chỉ, cổng, giờ, giá và sức chứa theo chế độ.
- **AC-01** · Bãi thường đủ 20 suất không có sơ đồ gửi thành công ở PENDING, chưa hiển thị công khai.
- **AC-02** · Hồ sơ bị từ chối không thể công khai bằng thao tác mở khóa. Sửa và gửi lại phải qua duyệt.

### US2 · Tạm khóa an toàn · P1

Quản trị viên cần ngừng nhận khách mà xe bên trong vẫn ra được.

- **FR-02** · Chặn đặt và xe vào mới, ẩn bãi khỏi tìm kiếm, giữ quyền tra phí, thanh toán và ra xe.
- **AC-03** · Đang có một xe và hai suất, khóa bãi thì xác nhận OTP đang dở không tạo thêm suất, xe đã trả được ra.
- **AC-04** · Hai suất xuất hiện trong danh sách cần xử lý. Nhân viên xác nhận kết quả từng suất và không ghi nhận xe vào khi bãi đang khóa.

## Ngoại lệ

Không tự hủy hàng loạt khi tạm khóa. Suất HELD vẫn theo hạn gốc, ARRIVED cần đối chiếu. Khi mở lại, xác minh sức chứa và vị trí trước khi nhận.

## Tiêu chí thành công

**SC-01** · Không phát sinh lượt vào hoặc suất mới sau thời điểm khóa có hiệu lực. Mọi lượt đang gửi có thể hoàn tất theo quy tắc phí.

## Quyết định và giới hạn

Theo quyết định D03. Cách báo khách qua SMS nằm ngoài demo.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).

## Giai đoạn A · Điều kiện nhận xe và thay đổi giờ

- Chọn 24/7 hoặc một khoảng HH:mm chính xác. Giờ đóng sớm hơn giờ mở là ca qua đêm. Hai mốc trùng nhau bị từ chối. Giá 0 đồng cần xác nhận miễn phí. Trần để trống nghĩa là không giới hạn.
- Sửa giờ và xác nhận giữ suất dùng cùng giao dịch khóa sức chứa. Giờ mới phải bao phủ từ hiện tại tới hạn tất cả suất HELD còn hiệu lực. Có xe ARRIVED thì giữ nguyên giờ cho tới khi nhân viên xử lý.
- Bãi được duyệt có thể hoàn tất xe đã được ghi nhận đến trong giờ, kể cả sau giờ đóng nếu chưa tới hạn đối chiếu. Sau hạn này vẫn giữ suất để đối chiếu. Không áp dụng ngoại lệ khi tạm khóa hoặc với xe vãng lai.
