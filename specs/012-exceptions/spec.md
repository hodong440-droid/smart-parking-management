# 012 · Ngoại lệ và sự cố vận hành

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Nhân viên xử lý xe đến muộn, bãi tạm khóa, lượt lâu, mất kết nối và mâu thuẫn dữ liệu mà không trả trùng chỗ.

## Hiện trạng đã đối chiếu

Incidents lưu hàng đợi, người xử lý và kết quả. Xe ở lâu được đánh dấu NeedsReview. Suất ARRIVED quá hạn vẫn chiếm chỗ đến khi được xử lý.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Bãi tạm khóa và khách đã đến · P1

Nhân viên cần biết khách nào đang giữ suất hoặc đã đến trong lúc ngừng nhận.

- **FR-01** · Hàng đợi chỉ thuộc bãi mình. Dừng nhận mới và giữ nguyên quyền ra của xe đã vào.
- **AC-01** · HELD trước lúc khóa hiện trong danh sách. Nhân viên có thể ghi nhận không tiếp nhận, hủy suất với lý do. Khi hết hạn trước xử lý, không hoàn thêm suất.
- **AC-02** · ARRIVED quá hạn vẫn chiếm suất. Chỉ giải phóng sau khi xác minh chưa vào. Xử lý cùng sự cố hai lần không đổi số chỗ lần hai.

### US2 · Mâu thuẫn và mất kết nối · P1

Nhân viên cần khôi phục trạng thái sau khi kết quả gửi yêu cầu bị mất hoặc xe ở lâu.

- **FR-02** · Ưu tiên truy lại kết quả theo mã. Thiếu bằng chứng không tự kết thúc lượt hoặc xác nhận tiền.
- **AC-03** · Xe ở quá ngưỡng được gắn NeedsReview khi tác vụ chạy. Xe vẫn chiếm chỗ và có thể hoàn tất đúng quy trình.
- **AC-04** · Mất phản hồi sau khi máy chủ đã ghi giữ suất hoặc thanh toán, thử lại trả kết quả cũ hoặc cho phép tra cứu mà không tạo bản ghi thứ hai.

## Ngoại lệ

Nếu xe có thể đã vào nhưng thiếu lượt, giữ suất, báo chủ bãi đối chiếu. Không xác nhận xe chưa vào chỉ để tăng số trống. Không cho nhân viên tự tạo chứng từ thu bù.

## Tiêu chí thành công

**SC-01** · Mỗi ngoại lệ có một kết luận có thể truy vết hoặc còn hiển thị chờ xử lý. Không có lượt tự đóng chỉ vì quá giờ.

## Quyết định và giới hạn

Áp dụng D03. Theo D05, khách thiếu SĐT hoặc mất quyền truy cập số đã liên kết cần đối chiếu và thanh toán tại cổng. Không cấp lại mã lượt.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).
