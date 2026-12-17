# Sổ quyết định nghiệp vụ

[Mục lục](README.md) · Cập nhật 15/12/2026

Phân biệt quyết định về sản phẩm, đề xuất thiết kế và hành vi đang chạy. Các thay đổi được mô tả ở đây chưa tự thay đổi mã hoặc SQL.

## D01 · Đã áp dụng cho lượt mới

Chủ đồ án giao lựa chọn phương án. Áp dụng đúng nghĩa “miễn 15 phút đầu” để khách dễ tính nhẩm. Trừ một lần ở đầu lượt. Sau đó mỗi đơn vị bắt đầu tính đủ một đơn vị. Áp trần cho từng 24 giờ liên tiếp từ lúc vào. Không tính lại thời gian miễn khi sang ngày, đổi ca hoặc trả bổ sung. Giữ cách cũ cho lượt mở trước lúc chuyển đổi. Chốt biểu giá tại lúc vào cho lượt mới.

Ví dụ với 25.000đ mỗi 60 phút, miễn 15 phút và trần 150.000đ mỗi 24 giờ.

| Thời gian | Phiên bản cũ | Lượt mới D01 | Giải thích |
|---|---:|---:|---|
| 15 phút | 0đ | 0đ | Trong ngưỡng |
| 15 phút 1 giây | 25.000đ | 25.000đ | Bắt đầu đơn vị 1 |
| 65 phút | 50.000đ | 25.000đ | Còn 50 phút tính phí |
| 75 phút | 50.000đ | 25.000đ | Đủ một đơn vị |
| 75 phút 1 giây | 50.000đ | 50.000đ | Bắt đầu đơn vị 2 |
| 24 giờ | 150.000đ | 150.000đ | Chạm trần kỳ 1 |
| 24 giờ 1 phút | 175.000đ | 175.000đ | Thêm đơn vị đầu kỳ 2 |

Báo giá có hạn 5 phút. Trong hạn ra, xe đã thanh toán được ra mà không tính thêm. Sau hạn ra, tính lại tổng theo chính sách của lượt, trừ phần đã thu và chỉ thu phần dương. Nếu còn 0đ vẫn cho ra. [Chi tiết 008](008-fees-payments/spec.md).

## D02 · Đã chốt với chủ đồ án

Mô phỏng cả thanh toán gửi xe và gia hạn gói. Mỗi loại có chứng từ và báo cáo đối soát riêng. Không gửi tiền thật. Giao dịch mô phỏng phải nhận diện được. Chỉnh hạn thủ công cần lý do, không tạo doanh thu. Sổ gia hạn hiện dùng ServiceRenewals. Xem [008](008-fees-payments/spec.md), [009](009-reporting/spec.md) và [010](010-service-plans/spec.md).

## D03 · Đã chốt với chủ đồ án

Khi tạm khóa bãi, dừng nhận mới, xe đang gửi tiếp tục tra phí, thanh toán và ra. Nhân viên giải quyết suất giữ. Đề xuất cách cụ thể theo [004](004-lot-management/spec.md) và [012](012-exceptions/spec.md).

| Khi khóa | Xử lý |
|---|---|
| Đang xem hoặc chờ OTP | Ẩn bãi, kiểm tra lại khi xác nhận, không tạo suất |
| HELD | Giữ hạn gốc, báo khách khi tra mã, cho hủy hoặc xử lý có lý do. Không tự chuyển sang bãi khác |
| ARRIVED | Vẫn chiếm suất, nhân viên xác minh xe thực sự chưa vào trước khi giải phóng |
| PARKING hoặc PAID | Giữ lượt và ô, cho hoàn tất thanh toán và xác nhận ra |
| Xe vãng lai | Không nhận vào, hướng khách tìm bãi khác |
| Mở lại | Kiểm tra sức chứa, cổng và ngoại lệ trước khi công khai |

## D04 · Phạm vi và tham số demo

Khách đi ô tô không cần tài khoản. Dùng OTP mô phỏng, giữ suất chung, xác nhận ô sau khi tới. Bãi thường theo lượt, bãi sơ đồ đối chiếu từng ô. Ưu tiên OCR thật có nhân viên kiểm tra. Ba ghim cổng hiện là vị trí mẫu.

Các ngưỡng thử lấy từ [002](002-nearby-reservation/spec.md). Tối đa 5.000 m và 900 giây. Cộng 5 phút, chặn dưới 10 và trên 20 phút. Khi xác nhận đã đến trước hạn, giữ đến thời điểm muộn hơn giữa hạn gốc và 3 phút sau lúc đến. Quá hạn xử lý phải đối chiếu.

## D05 · Đã duyệt gửi ô tô không vé

1. Tại cổng, tìm suất theo đúng bãi và biển đã xác nhận. Nếu đã đặt, dùng khóa SĐT của suất đó. Vãng lai có thể để trống SĐT. Không gắn SĐT vào xe hoặc kế thừa từ lần trước. Mã và QR đặt chỗ chỉ phục vụ quản lý suất trước khi vào.
2. Tra phí trên web cần đúng biển, số di động của lượt hiện hành và OTP. Không hiển thị thông tin khi sai. Cùng phản hồi khi không có lượt, sai số hoặc OTP không hợp lệ. OTP dùng một lần, tối đa 5 lần thử, hết hạn sau 3 phút, gửi lại sau 30 giây. Development hiển thị OTP mô phỏng, chưa chứng minh quyền sở hữu điện thoại thật.
3. Quyền xem và thanh toán chỉ cho một lượt PARKING hoặc PAID, tối đa 10 phút, thu hồi khi đóng hộp thoại. Cột Ticket cũ giữ cho tương thích dữ liệu, không cấp cho khách và không dùng để xác thực.
4. Mọi khách đều có thể trả tại cổng. Nhân viên kiểm tra xe tại bãi được giao và xác nhận khoản đã thu, tiền mặt hoặc chuyển khoản mô phỏng. Phải đối chiếu trước khi cho ra. Khi khách đồng ý, nhân viên có thể lưu ảnh chụp lúc vào đến lúc xác nhận ra. Ảnh ra chỉ xem tại trình duyệt. Khi không có ảnh, kiểm tra trực tiếp. Nếu nghi ngờ, dừng xác nhận và báo quản lý.

D05 thay các hướng dẫn cấp vé trước đây, kể cả ví dụ trong báo cáo lịch sử.

## Còn cần quyết định trước khi mở rộng

| Chủ đề | Hướng tạm dùng trong tài liệu | Ảnh hưởng |
|---|---|---|
| Ca trực | Ca là nhãn phân công và nhóm báo cáo, không chặn đăng nhập theo giờ | 005, 009 |
| Hết hạn gói | Hiện cảnh báo, không cản xe ra. Chưa quyết định tính năng bị hạn chế | 010 |
| Nhật ký và ảnh | Không lưu ảnh OCR từ webcam theo mặc định. Chưa chốt thời hạn giữ nhật ký | 006, 011 |
| Thực địa | Cần xác minh tọa độ, bộ ảnh và ngưỡng OCR trước khi công bố độ chính xác | 001, 002, 006 |
