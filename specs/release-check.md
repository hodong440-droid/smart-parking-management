# SmartParking · Kiểm tra bản demo ngày 15/12/2026

Bản mã d2065c5, mốc trước khi sửa 6443164. [Bảng từng ca](acceptance-register.md) ghi 47 ca đạt theo phạm vi demo và 6 ca một phần. Chưa nghiệm thu toàn bộ. [Biên bản thực địa](field-check.md) để trống đến khi có số đo.

## Những gì đã chạy

- Windows, SQL Server Express 15.0.2000.5, .NET 10, Edge 159.0.4402.55. Bản sao Git sạch build Release không lỗi, không cảnh báo. EF không có thay đổi mô hình chờ migration. Rules đạt 55/55, gồm mốc nhận xe trước hạn một giây, đúng hạn, thử lại và giới hạn hành trình.
- Mã ứng dụng cùng phiên bản trong thư mục làm việc chạy PhaseOne, PhaseTwoThree và PhaseFour. Thử lại tranh suất và Edge từ bản Git sạch. Dữ liệu giả tách riêng trên cổng 5176 và 5177. Đã dừng máy chủ thử và dọn các database thử. Không phát hành lên GitHub.
- Cài mới 14 migration. Trên database thử vừa tạo có dữ liệu demo, quay về TicketlessParking rồi nâng lại bản mới nhất. Trước và sau đều 3 bãi, 322 ô lưới, 4 lượt, 4 xe, tổng AmountPaid 50.000đ, checksum hạn gói không đổi. Bộ này có 0 suất đặt và 0 giao dịch, chưa chứng minh khả năng chuyển đổi mọi lịch sử thanh toán. Không hạ migration trên dữ liệu đang dùng.
- Kiểm tra ghim mẫu A khi đổi trạng thái B, khởi động lại ứng dụng thử, 322 ô và checksum 338690064 không đổi. Edge chặn tải ngoài, kiểm tra dự phòng 2D khi thiếu WebGL, không xác nhận chất lượng nền bản đồ trực tuyến.
- 19 lượt mở trang theo vai trò ở 390, 680, 768 và 1360 px. Trước sửa có tràn ở trang quản trị gói và thanh toán chủ bãi. Sau sửa không tràn trang, không lỗi JavaScript ghi nhận. Đã thử từ chối GPS, tìm rỗng, Escape và trả focus. 680 px chỉ mô phỏng chiều rộng khi phóng to, chưa xác nhận zoom thật 200% và QR dài. Chưa quay video.
- Đã mở rồi tắt webcam 1280 × 720 một lần, xử lý OCR cục bộ, không lưu ảnh webcam. Ảnh chữ tổng hợp và ảnh trắng là kiểm thử riêng. Thiếu bộ ảnh thật có đáp án, tọa độ cổng đã khảo sát và lộ trình thực tế. Còn bốn task 001-T003, 002-T002, 002-T010, 006-T002.

## Điểm cần lưu ý khi trình diễn

Khách vãng lai không số điện thoại xử lý tại cổng. Tra phí trực tuyến cần số điện thoại đúng lượt và OTP. Gửi lại yêu cầu đặt đã thành công cần cùng mã yêu cầu và OTP đúng trong 3 phút. Bằng chứng này nằm trong bộ nhớ một tiến trình. Sau khi khởi động lại, dùng chức năng tìm suất bằng OTP mới. OTP, thu trực tuyến và gia hạn đều mô phỏng.

## Chạy lại

Từ bản Git sạch, dùng hướng dẫn [khởi động](../README.md). Chạy `dotnet restore tests/Rules/Rules.csproj`, `dotnet build -c Release`, `dotnet run --project tests/Rules -c Release` và `dotnet ef migrations has-pending-model-changes --configuration Release --no-build`.

Mỗi nhóm tích hợp dùng một database thử mới, cấu hình DefaultConnection trùng SP_TEST_DB, chạy migration và seed demo trước khi khởi động máy chủ Development. Mật khẩu seed trùng SP_TEST_PASSWORD và khóa cổng ngẫu nhiên chỉ truyền qua môi trường. Không dùng tên database đang làm việc. Dùng Node, sqlcmd, Playwright và Edge.

1. Cổng 5176, SmartParking_Test_P1_ với 8 ký tự hex viết hoa. Chạy vehicle.cjs rồi access-audit.cjs trong tests/PhaseOne với SP_TEST_TICKETLESS=1.
2. Cổng 5177, SmartParking_Test_P23_ với 8 ký tự hex viết hoa. Chạy tests/PhaseTwoThree/verify-p2-p3.cjs rồi tests/PhaseFour/verify-p4.cjs.
3. Dựng lại bộ P23 mới, đặt SP_TEST_URL là http://localhost:5177 và SP_CAMERA_ONCE=no. Chạy tests/Acceptance/boundaries.cjs rồi tests/Acceptance/screens.cjs. Không tự động mở camera khi kiểm thử lại.

Để phục hồi demo, dừng máy chủ thử, trỏ đến một database thử mới, áp migration và seed lại. Giữ nguyên database làm việc. Nếu triển khai thật, xem [kế hoạch sao lưu](https://github.com/hodong440-droid/smart-parking-management/blob/60179f6e55e26a7105a33986cc3024e69a744d90/specs/completion-plan.md).
