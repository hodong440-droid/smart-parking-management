# 007 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phụ thuộc 001, 004 và 006. Dùng 012 khi sức chứa không khớp.

[`Services/Availability.cs`](../../Services/Availability.cs) · [`Controllers/HomeController.cs`](../../Controllers/HomeController.cs) · [`Views/Home/IndoorMap.cshtml`](../../Views/Home/IndoorMap.cshtml) · [`Controllers/StaffController.cs`](../../Controllers/StaffController.cs) · [`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs)

## Thiết kế và dữ liệu

ParkingMapCells dùng khóa vị trí theo bãi, tầng, hàng, cột. Một ô SLOT có mã, trạng thái và vùng. Mỗi lượt mở có tối đa một SlotId. Đề xuất lịch sử riêng chỉ khi cần truy vết sau khi xe ra.

Từ cổng duyệt ngang dọc qua ROAD, cặp RAMP_UP và RAMP_DOWN cùng hàng cột ở hai tầng kề. Dừng tại ô đích. Đường hiển thị phải theo cùng quy tắc máy chủ. Tải lại trạng thái khi ô đổi.

## Thứ tự triển khai

1. **US1** · Đối chiếu đường đi giữa Services/Availability.cs và Views/Home/IndoorMap.cshtml, hiển thị rõ mục đích tuyến.
2. **US2** · Kiểm tra AssignSlot và ToggleCadSlotStatus trong Controllers/StaffController.cs cùng ToggleSlotMaintenance tại Controllers/OwnerController.cs.

## Kiểm tra nguyên tắc và phát hành

Nếu dữ liệu thực tế không khớp sơ đồ, dừng nhận mới khi chưa xác minh được. Giữ lưới cũ nếu nhập thất bại.

Không có hai lượt mở dùng một ô và không có tuyến đi xuyên ô khác. Việc xem sơ đồ không tự thay đổi sức chứa.

Khoảng cách mô phỏng và vị trí GPS ước lượng cần có nhãn riêng. Chưa có cảm biến định vị trong nhà.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 007 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
