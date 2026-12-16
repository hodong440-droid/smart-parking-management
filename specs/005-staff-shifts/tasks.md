# 005 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Phân công

- [x] T001 [US1] Đối chiếu CreateStaff và UpdateStaff trong Controllers/OwnerController.cs, kiểm tra lại bãi tại Controllers/StaffController.cs. (FR-01)
- [x] T002 [US1] Thử chuyển hợp lệ, sai chủ, vượt hạn mức và gửi từ trang cũ. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 005.

## US2 · Bàn giao giữa các ca

- [x] T003 [US2] Bổ sung tổng hợp theo bãi trong Views/Staff/Index.cshtml và tách nhãn ca khỏi thống kê trong Controllers/OwnerController.cs. (FR-02)
- [x] T004 [US2] Dựng dữ liệu sát cả ba mốc và qua nửa đêm, kiểm tra số lượt và số tiền. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 005.

## Bổ sung ngày 16/12/2026

Nhân viên xem ba mốc giao ca gần nhất của bãi mình. Xe vào trước mốc, chưa ra hoặc ra sau mốc được tính bàn giao, kể cả đã trả phí còn trong bãi. Xe ra đúng mốc được loại. Dựng lại từ giờ vào và ra, không ghi thêm lượt. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
