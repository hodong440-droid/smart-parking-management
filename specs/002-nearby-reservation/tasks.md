# 002 · Công việc theo đặc tả

## US1 · Tìm đường và thời hạn

- [x] T001 [US1] Xếp bãi theo hành trình và kiểm tra ngưỡng trong wwwroot/js/parking.js, Services/GuestAccess.cs và tests/Rules/Program.cs theo AC-01 đến AC-04.
- [ ] T002 [US1] Kiểm thử thực địa tuyến lái xe và lỗi GPS trong Services/GuestAccess.cs theo AC-04 và AC-11.

- [x] Sprint 7 · [#8](../phase-b.md#routing) · Tái hiện và sửa HTTP 403, thử tuyến gần và xa bằng tọa độ mẫu, dự phòng khi GPS, nền hoặc định tuyến gián đoạn. T002 vẫn chờ khảo sát.

## US2 · Giữ suất và khôi phục

- [x] T003 [US2] Tạo Reservations và chỉ mục chống yêu cầu lặp trong Models/Reservation.cs và Data/AppDbContext.cs.
- [x] T004 [US2] Thực hiện OTP demo, giữ suất, lấy lại QR và hủy trong Controllers/BookingController.cs theo AC-05 đến AC-08.
- [x] T005 [US2] Kiểm tra tranh suất cuối, gửi lặp và giờ đóng trong Services/ParkingOperations.cs và tests/Rules/Program.cs.
- [x] T006 [US2] Bổ sung kiểm thử mất kết nối, khóa bãi và thay đổi sức chứa khi chờ OTP trong tests/ theo AC-12. (Xem [báo cáo giai đoạn 2 & 3](../phase-2-3-report.md))

## US3 · Qua cổng và thanh toán

- [x] T007 [US3] Đọc biển từ ảnh, giữ kết quả khi xác nhận đến và ghi lý do sửa trong wwwroot/js/plate.js và Controllers/StaffController.cs.
- [x] T008 [US3] Chuyển suất thành lượt, gán ô, đổi ô và trả chỗ trong Services/ParkingOperations.cs và Controllers/StaffController.cs theo AC-09 và AC-10.
- [x] T009 [US3] Tra phí và kiểm tra thanh toán mô phỏng lặp trong Controllers/ApiController.cs.
- [ ] T010 [US3] Đo độ chính xác của wwwroot/js/plate.js trên webcam và ảnh biển một dòng, hai dòng, thiếu sáng.
- [x] T011 [US3] Kiểm thử luồng nhận xe và thanh toán theo [quy tắc D01](../decisions.md) sau khi triển khai 008 trong Services/PricingService.cs. (Xem [báo cáo giai đoạn 2 & 3](../phase-2-3-report.md))

## Bổ sung ngày 16/12/2026

Yêu cầu vị trí mới khi bấm GPS, báo độ chính xác nếu có. Không dùng ghim kéo tay để giữ chỗ. Chưa xác minh tuyến thực địa. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
