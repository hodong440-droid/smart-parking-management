# 006 · Nhận diện ô tô và vận hành cổng

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Nhân viên nhận xe từ ảnh hoặc webcam, kiểm tra kết quả, xử lý lượt đến và xe ra theo đúng bãi.

## Hiện trạng đã đối chiếu

Tesseract.js đọc ảnh tại trình duyệt, hỗ trợ webcam, nhập tay và yêu cầu lý do sửa. Đã thử webcam, chưa có bộ ảnh thực địa có nhãn để đo độ chính xác.

### Định dạng cố định trong phạm vi đồ án

Biển ô tô gồm hai chữ số, một chữ cái A–Z và năm chữ số. Chấp nhận chữ thường, khoảng trắng, dấu gạch nối sau chữ và dấu chấm trước hai số cuối. Từ chối biển bốn số cuối hoặc hai chữ cái. Không suy đoán ký tự OCR. Kiểm tra khi nhập và trước khi ghi tại cổng vào, ra và đặt chỗ. Tìm kiếm vẫn nhận một phần biển số.

Đã kiểm tra bằng Rules và Edge với các trường hợp thiếu, thừa, sai vị trí và sai ký tự. SQL Server từ chối biển bốn số cuối trong database thử. Chưa đo nhận diện camera thật trong lần này.

### Định danh xe theo biển

Khi nhận xe, chuẩn hóa `37a-321.09` thành `37A32109`. Mỗi biển dùng lại một mã XE ở mọi bãi. Nhân viên và chủ chỉ tra cứu trong phạm vi đã phân quyền. Cổng vẫn cần xác nhận biển. Mỗi lần gửi tạo một lượt với mã riêng để tra cứu và thanh toán. Đặt chỗ hoặc bị từ chối vào cổng không tạo xe.

[Kiểm thử tích hợp](../../tests/PhaseOne/vehicle.cjs) trên database demo mới ở cổng 5176 với SP_TEST_DB và Security__GateApiKey riêng đã xác nhận hai yêu cầu đồng thời chỉ mở một lượt, sau khi ra và vào bãi khác mã xe vẫn giữ nguyên. Hai lượt độc lập, không trả mã lượt cho khách. Việc đổi biển hoặc cấp lại biển cho xe khác cần quy trình riêng.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Đọc và xác nhận · P1

Nhân viên cần thấy ảnh cạnh kết quả và có thể sửa khi ánh sáng kém.

- **FR-01** · Không tự tạo lượt khi OCR trả kết quả. Cho phép nhập tay khi không đọc được.
- **AC-01** · Ảnh 37A-123.45 cho phép đối chiếu 37A12345. Bấm đã đến vẫn còn ảnh. Sửa biển phải ghi lý do.
- **AC-02** · Từ chối camera hoặc ảnh không có biển thì không tự điền dữ liệu giả hay tạo lượt.

### US2 · Nhận và trả xe · P1

Nhân viên kiểm tra biển, nhận xe không vé. Hệ thống tự khớp suất của bãi. SĐT vãng lai là tùy chọn.

- **FR-02** · Đối chiếu trạng thái bãi, biển, mã, lượt mở và số suất trong giao dịch.
- **AC-03** · Mã khác bãi hoặc không khớp biển không sinh lượt. Gửi đúng hai lần chỉ có một lượt đang mở.
- **AC-04** · Xe chưa đủ phí bị giữ trạng thái. Khi đủ điều kiện ra, trả ô đúng một lần dù gửi lặp.

## Ngoại lệ

Khi camera ngắt, dừng luồng và giữ phương án thủ công. Trường hợp không chắc xe đã qua cổng chuyển 012.

## Tiêu chí thành công

**SC-01** · Không có lượt tự mở do OCR. Mọi lần thay kết quả đọc đều có giải trình. Báo cáo OCR phân biệt đúng, sai và không đọc được.

## Quyết định và giới hạn

Chỉ ô tô. Webcam thật và ngưỡng chính xác cần đo. Không đưa điều khiển thiết bị vật lý vào phạm vi này.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).
