# 002 · Giữ suất gần cổng và nhận xe

[Đặc tả](spec.md) · [Công việc](tasks.md) · [Kế hoạch chung](../../PROJECT_PLAN.md)

## Mục tiêu và phụ thuộc

Phụ thuộc [001](../001-lot-availability/plan.md). Khách không đăng nhập có thể giữ chỗ gần cổng, lấy lại mã, chuyển sang lượt gửi rồi tra phí và ra bãi.

## Thiết kế

- US1 · POST /Booking/Estimate tách lộ trình lái xe khỏi điểm tìm kiếm. Thử nghiệm ngưỡng 5.000 m và 900 giây, cộng 5 phút dự phòng, giới hạn 10–20 phút. Kiểm tra lại khi xác nhận.
- US2 · POST /Booking/Otp và /Booking/Confirm xác minh số theo mục đích. Bảng Reservations lưu khóa HMAC, mã đặt, mã yêu cầu, thời hạn UTC và trạng thái. Dùng /Booking/Cancel để hủy. OTP mới cho phép lấy lại mã đang hoạt động.
- US3 · Nhân viên đánh dấu ARRIVED và đối chiếu ảnh hoặc webcam. ParkingOperations nhận xe trong giao dịch, chuyển HELD hoặc ARRIVED sang USED, gán ô nếu có sơ đồ và liên kết SĐT theo D05. Thanh toán mô phỏng theo báo giá. Xe ra trả đúng một chỗ.

## Đối chiếu nguyên tắc

Dùng giao dịch và chỉ mục duy nhất để bảo vệ suất cuối. Hết hạn HELD trả suất, quá giờ ARRIVED cần nhân viên xử lý. Mã QR chỉ chứa mã riêng. Không lưu ảnh OCR vào bảng đặt. Chưa bật SMS hay thanh toán thật.

## Nghiệm thu

Chạy `dotnet run --project tests/Rules` và kiểm thử trên SQL Server riêng cho trường hợp gửi lặp, đặt đồng thời, đổi ô và hủy. Kiểm thử GPS, webcam với dữ liệu thực được theo dõi riêng trong [nhật ký chung](../acceptance-register.md).
