# SmartParking · Kế hoạch triển khai 001–002

Mốc kiểm tra 15/12/2026 · master 0f923b7, giữ thay đổi Pkcs và cấu hình local đang có.

**Hiện trạng trước thay đổi** · [Quyết định thiết kế](plan.md) · Giữ MVC, EF Core, SQL Server, ba vai trò và sơ đồ mô phỏng. Mã ban đầu ép mọi bãi nộp sơ đồ, tự thêm tầng, gán tọa độ theo thứ tự, xử lý cổng ở ba nơi và tra cứu công khai bằng biển số. Chưa có đặt chỗ hoặc OTP. 6 migration, 3 bãi mẫu và 4 lượt gửi trong SmartParking_Local. Không có lượt mở trùng biển trong cùng bãi khi kiểm tra.

## Công việc
- [x] T01 · Sao lưu có kiểm tra, tạm dừng watcher, bảo vệ dữ liệu cũ.
- [x] T02 · Migration bổ sung tọa độ cổng, sức chứa, chế độ bãi, giữ suất, mã lượt, giới hạn đồng thời. Ngăn tự tạo dữ liệu khi khởi động.
- [x] T03 · Tính sức chứa dùng chung và xác minh đường đi. Cho đăng ký bãi thường, kiểm tra nhập sơ đồ. AC-01 đến AC-10 của 001.
- [x] T04 · Tìm bãi, xếp theo thời gian lái xe, kiểm tra điều kiện giữ từ vị trí xe. Phân biệt lộ trình mô phỏng. AC-01–04, 11–12 của 002.
- [x] T05 · OTP demo, giữ một suất, khôi phục QR, hủy và hết hạn. AC-05–08 của 002.
- [x] T06 · Xác nhận tại cổng, chuyển suất thành lượt đúng một lần, gợi ý ô, giải phóng sau khi ra. AC-09–10 của 002.
- [x] T07 · Kết nối đọc biển ô tô thật từ ảnh hoặc webcam, mã riêng cho lượt, tách thanh toán mô phỏng.
- [x] T08 · Kiểm thử trên dữ liệu tách biệt, đối chiếu migration, cập nhật Local và khởi động lại.

## Phạm vi
Dùng các ngưỡng thử nghiệm của 002. Giữ cách tính miễn ban đầu hiện tại, cảnh báo lượt lâu thay vì tự kết thúc. Không gửi SMS thật, thu tiền thật, điều khiển thiết bị vật lý hay thay đổi hai database khác. Các chính sách kinh doanh ngoài 001–002 cần được chốt riêng.

## Kết quả nghiệm thu ngày 15/12/2026

- Build .NET 10 đạt 0 lỗi và 0 cảnh báo. EF Core báo không có thay đổi mô hình thiếu migration. Kiểm tra JavaScript và git diff đều đạt.
- 22/22 trường hợp trong [tests/Rules](../tests/Rules/Program.cs) đạt. Bao gồm xe đã trả chưa ra, đổi lượt, hạn chính xác, ô cô lập, ô đang bảo trì, trường hợp cần xác minh, lộ trình sát ngưỡng, giờ qua đêm và trần phí.
- Chạy Edge trên database thử riêng. Khách giữ suất bằng OTP demo. Nhân viên nhận xe và đổi từ B1 sang A2. Mã lượt trả về đúng ô mới, sơ đồ dẫn tới A2. Xe ra trả lại đúng một suất. Chủ bãi thay được sức chứa, bãi chờ duyệt không xuất hiện công khai, sơ đồ sai biên bị từ chối. Các màn hình chủ bãi, nhân viên và quản trị đã mở được khi ngắt CDN.
- Kiểm thử đồng thời trong SQL Server. Hai yêu cầu tranh suất cuối chỉ tạo một suất. Thử lại đúng mã, lấy lại mã qua OTP mới giữ nguyên hạn, từ chối OTP sai hoặc dùng lại. Hủy lặp chỉ trả một suất. Xác nhận hai lần một báo giá chỉ cộng tiền một lần, xe PAID vẫn chiếm chỗ.
- Chuyển đổi Local từ 6 lên 8 migration. Vẫn 3 bãi, 4 lượt, 518 ô lưới gồm cả đường và tường. Có 4 Ticket khác nhau. Trạng thái 2 PARKING, 1 COMPLETED và 1 EXPIRED như trước. Không tạo đặt chỗ thử trong Local.
- Trên ảnh tổng hợp, OCR đọc đúng 37A-123.45 thành 37A12345. Đã kiểm tra ảnh và kết quả còn nguyên khi đánh dấu đã đến cổng, lý do sửa OCR xuất hiện trong lượt gửi. Màn hình trang chủ được kiểm tra ở chiều rộng 390 và 1.360 px.
- Sau cập nhật, http://localhost:5075 trả về HTTP 200 và có tác vụ tự tải lại trình duyệt. Ba bãi ở thời điểm kiểm tra lần lượt còn 8/10, 8/10 và 36/44 suất. Đây là dữ liệu minh họa. Chưa xác minh sức chứa ngoài thực tế.

## Nghiệm thu thực địa và phần còn lại

- [ ] T09 · Xác minh tên, sức chứa và vị trí thật từng cổng. Kiểm thử GPS ngoài thực địa và lộ trình trực tuyến với dữ liệu thật. Đường nền và tìm địa chỉ cần mạng.
- [ ] T10 · Đánh giá webcam thật với biển một dòng, hai dòng và điều kiện thiếu sáng. Kết quả đọc trên ảnh tổng hợp chưa đo được độ chính xác ngoài thực tế.
- [ ] T11 · Triển khai và kiểm tra D01 trong [008](008-fees-payments/tasks.md), đối soát thanh toán và gia hạn mô phỏng theo D02 trong [009](009-reporting/tasks.md) và [010](010-service-plans/tasks.md).
- [ ] T12 · Kiểm thử bổ sung với dữ liệu lớn, các ca mất kết nối trong lúc giữ, tạm khóa bãi đang có suất và đối chiếu từng tiêu chí AC còn lại. Bản demo đã kiểm tra các luồng chính, chưa nghiệm thu toàn bộ trường hợp vận hành.
