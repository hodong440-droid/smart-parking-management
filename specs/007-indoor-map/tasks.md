# 007 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử mã & đồng thời](../phase-2-3-report.md)

## US1 · Dẫn đường khi tới bãi

- [x] T001 [US1] Đối chiếu đường đi giữa Services/Availability.cs và Views/Home/IndoorMap.cshtml (chặn tuyến đi xuyên ô khác), hiển thị rõ mục đích tuyến + chú giải và tự chuyển 2D khi thiếu WebGL. (FR-01)
- [x] T002 [US1] Dùng sơ đồ có hai tầng và một ô cô lập. Kiểm tra tầng đích, loại bỏ ô cô lập, chặn sơ đồ giả ở bãi thường và đối chiếu dữ liệu SQL. (AC-01, AC-02)

## US2 · Đổi ô và bảo trì

- [x] T003 [US2] Kiểm tra AssignSlot (chặn ô cô lập, ghi nhật ký Session.Slot) và ToggleCadSlotStatus trong Controllers/StaffController.cs cùng ToggleSlotMaintenance tại Controllers/OwnerController.cs. (FR-02)
- [x] T004 [US2] Gửi đồng thời hai lệnh đổi ô và lệnh đổi ô tranh với bảo trì, xác nhận bảo toàn số suất từ /Home/Capacity. (AC-03, AC-04)

## Bổ sung ngày 16/12/2026

So sánh trạng thái có xe hoặc trống theo từng ô và thời điểm với nhãn độc lập. Tách kiểm thử dữ liệu lượt khỏi phép đo thị giác. Kết quả đo không tự thay đổi sức chứa. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
