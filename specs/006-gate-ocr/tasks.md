# 006 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử mã & tích hợp](../phase-2-3-report.md)

## US1 · Đọc và xác nhận

- [x] T001 [US1] Kiểm tra vòng đời camera (bao gồm ngắt kết nối giữa chừng) và trạng thái lỗi ở wwwroot/js/plate.js, Views/Staff/_Gate.cshtml, lưu lý do tại Controllers/StaffController.cs. (FR-01)
- [ ] T002 [US1] Đo đúng toàn biển, sai, bỏ sót và thời gian trên ảnh thực địa một dòng, hai dòng, mờ, webcam thật và ảnh âm tính. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 006.

## US2 · Nhận và trả xe

- [x] T003 [US2] Đồng bộ kiểm tra của Controllers/ApiController.cs (gồm mã QR 32 ký tự và lý do sửa OCR) và Controllers/StaffController.cs qua Services/ParkingOperations.cs. (FR-02)
- [x] T004 [US2] Thử xe vãng lai, có hẹn, sai bãi, trùng biển và xe đã trả quá hạn ra. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 006.

## Bổ sung ngày 16/12/2026

Đo kết quả đọc trước khi sửa tay theo nguồn ảnh. Xóa dữ liệu xe trước khi đọc mẫu mới, chặn ghi khi đang đọc và cho nhập tay khi lỗi. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
