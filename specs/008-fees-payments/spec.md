# 008 · Tính phí và đối soát thu tiền

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Khách tra phí bằng biển, SĐT và OTP trước khi thanh toán mô phỏng. Chủ bãi kiểm tra từng lần thu và khoản chênh.

## Hiện trạng đã đối chiếu

Theo [D05](../decisions.md), thu tại cổng cho mọi xe. Nhân viên đối chiếu số tiền và xác nhận tiền mặt hoặc chuyển khoản. Ghi phương thức, nhân viên và sự kiện Payment.Gate trong giao dịch, vô hiệu báo giá đang chờ. Việc thu không tự trả suất. [Kết quả kiểm thử](../ticketless.md).

D01 lưu giá và phiên bản tại lúc vào. Lượt mới trừ thời gian miễn trước khi làm tròn. Báo giá có hạn 5 phút. Sổ đối soát phát hiện chênh lệch với AmountPaid.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Xem phí minh bạch · P1

Khách cần biết thời gian miễn và số đơn vị bị tính để kiểm tra hóa đơn.

- **FR-01** · Tách giá lượt cũ và quy tắc mới D01. Không làm tròn xuống giây vượt ngưỡng.
- **AC-01** · Miễn 15 phút, đơn vị 60 phút giá 25.000đ. 15 phút miễn hoàn toàn, 65 và 75 phút đều 25.000đ. 75 phút 1 giây là 50.000đ.
- **AC-02** · Với trần 150.000đ, ở 24 giờ 1 phút tính 175.000đ. Đổi giá bãi sau khi vào không làm đổi giá đã lưu của lượt mới.

### US2 · Thanh toán mô phỏng và đối soát · P1

Khách thử thanh toán một báo giá và chủ bãi kiểm tra chính xác khoản đã thu.

- **FR-02** · Một PaymentRef hợp lệ chỉ cộng tiền một lần. Mã đặt và Ticket cũ không có quyền thanh toán.
- **AC-03** · Báo giá đang hiệu lực được xác nhận hai lần chỉ tạo một khoản COMPLETED. Báo giá quá hạn chưa trả bị từ chối.
- **AC-04** · Lượt có 50.000đ đã trả nhưng chỉ truy được 25.000đ giao dịch thành công phải báo chênh 25.000đ, không tự cộng bù.

## Ngoại lệ

Quá hạn ra chỉ thu chênh dương. Chưa giải quyết được chênh lệch thì ghi nhận để đối chiếu theo 012. Không tự xóa chứng từ, ghi thu thật hoặc sửa số lịch sử.

## Tiêu chí thành công

**SC-01** · Tất cả ví dụ tính giá đạt đúng đến đồng. Tổng giao dịch thành công theo lượt khớp AmountPaid hoặc xuất hiện trong danh sách chênh.

## Quyết định và giới hạn

D01 áp dụng cho lượt mới. D02 xác định thanh toán mô phỏng có đối soát.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).

## Giai đoạn A · 16/12/2026

Tạm tính phí cho 1–1.440 phút trước khi giữ. Trừ miễn một lần, làm tròn theo đơn vị, áp trần ngày đầu. Phí chính thức chốt biểu giá khi vào. Xem [A3](../phase-a.md).
