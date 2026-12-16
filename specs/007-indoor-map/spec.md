# 007 · Sơ đồ mô phỏng và quản lý ô

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Khách xem tuyến mô phỏng tới ô đã gán. Nhân viên cập nhật ô thực tế và chủ bãi điều phối bảo trì.

## Hiện trạng đã đối chiếu

Máy chủ tìm đường BFS. Có đổi ô, tuyến đến ô đã gán và dự phòng 2D khi thiếu WebGL. Chưa lưu lịch sử đầy đủ của ô sau khi trả xe.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Dẫn đường khi tới bãi · P1

Khách đã xác minh biển và SĐT bằng OTP cần nhìn thấy đúng tầng và ô trong cả hai chế độ.

- **FR-01** · Phân biệt ô xem thử và ô đã gán. Không ghi dữ liệu khi người dùng chỉ xem hoặc chọn trên màn hình.
- **AC-01** · Lượt đã gán A2 mở từ kết quả tra phí đã xác minh thì tuyến mô phỏng kết thúc tại A2 dù ô đã được giữ cho xe này.
- **AC-02** · Tầng thiếu dốc hoặc ô bị cô lập không được gợi ý. Bãi thường không mở sơ đồ giả.

### US2 · Đổi ô và bảo trì · P1

Nhân viên cần sửa vị trí khi khách đỗ khác gợi ý.

- **FR-02** · Chỉ đổi sang ô trống, cùng bãi, có lối đi. Bảo trì không được làm thiếu số đã cam kết.
- **AC-03** · Đổi B1 sang A2 trả B1, gán A2 và giữ nguyên suất còn nhận.
- **AC-04** · Hai xe cùng chọn một ô thì chỉ một xe thành công. Ô đã gán hoặc bảo trì không được đánh dấu trống tùy ý.

## Ngoại lệ

Nếu dữ liệu thực tế không khớp sơ đồ, dừng nhận mới khi chưa xác minh được. Giữ lưới cũ nếu nhập thất bại.

## Tiêu chí thành công

**SC-01** · Không có hai lượt mở dùng một ô và không có tuyến đi xuyên ô khác. Việc xem sơ đồ không tự thay đổi sức chứa.

## Quyết định và giới hạn

Khoảng cách mô phỏng và vị trí GPS ước lượng cần có nhãn riêng. Chưa có cảm biến định vị trong nhà.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).
