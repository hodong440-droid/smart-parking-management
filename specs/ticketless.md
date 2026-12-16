# Gửi xe không vé · 15/12/2026

[Quyết định D05](decisions.md) · [Quy trình](workflows.md) · [Dữ liệu](database.md) · [Bộ kiểm thử](../tests/PhaseOne/ticketless.cjs)

| Công việc | Kết quả kiểm tra trên SQL Express thử và Edge |
|---|---|
| 002 · Đặt trước | Suất đúng biển và bãi tự chuyển sang USED, khóa số điện thoại gắn sang lượt. Khôi phục chỉ dành cho suất còn hiệu lực. |
| 006 · Cổng | Nhận xe không có số, kiểm tra xe ra, thu tiền mặt và trả suất. Ảnh thử tạo từ canvas lưu theo lựa chọn và xóa khi xe ra. Không sử dụng webcam thật trong đợt này. |
| 008 · Thu trực tuyến | Tra bằng biển và OTP, báo giá, thanh toán demo, thu hồi quyền khi đóng hoặc trả xe. Chặn tra cứu, báo giá và xác nhận bằng Ticket cũ. |
| 008 · Thu tại cổng | Từ chối thu lại khoản vừa ghi nhận. Nhân viên phải kiểm tra lại xe để cho ra sau thanh toán. Chưa đối soát với ngân hàng thật. |
| 003 · Riêng tư | Sai số và không có lượt trả cùng thông báo. Kiểm tra khóa sau 5 lần sai và OTP đã dùng. Lượt mới không kế thừa SĐT. |

Để chạy lại, dùng môi trường hoàn toàn tách biệt theo [hướng dẫn giai đoạn 1](phase-1-report.md), bật Development, cùng khóa cổng ngẫu nhiên Security__GateApiKey cho ứng dụng thử và Node. Đặt SP_TEST_TICKETLESS=1, cung cấp Playwright và Edge. Chạy `node tests/PhaseOne/vehicle.cjs` rồi `node tests/PhaseOne/access-audit.cjs`. Bộ thử thay giờ vào và giờ mở trên dữ liệu giả.

Đã sao lưu và xác minh bản sao trước [migration](../Migrations/20261215092531_TicketlessParking.cs). 4 lượt trên SmartParking_Local giữ nguyên mã, thời gian, trạng thái và số tiền. Hai lượt đang mở không có số liên kết, xử lý tại cổng. Không tự điền số từ hồ sơ xe.

OTP được hiển thị trực tiếp trong Development. Chỉ dùng dữ liệu giả khi diễn tập. Khi triển khai SMS thật cần cấu hình nhà cung cấp và khóa HMAC riêng ổn định. Quyền xem tạm và OTP hiện nằm trong bộ nhớ của một tiến trình.
