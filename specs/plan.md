# 001–002 · Kế hoạch kỹ thuật và thay đổi dữ liệu

15/12/2026 · [Tìm bãi](001-lot-availability/spec.md) · [Giữ chỗ gần bãi](002-nearby-reservation/spec.md) · [Nghiệm thu](tasks.md)

> Tài liệu này mô tả đợt 001–002. Thiết kế tiếp theo ở [lộ trình](architecture.md) và [sổ quyết định](decisions.md).

## Đánh giá trước khi sửa

Khung MVC, ba vai trò, đơn giá theo bãi, lượt gửi, giao dịch và sơ đồ lưới phù hợp với đồ án. Điểm thiếu chính là sự liên kết giữa ba câu hỏi của người dùng. Bãi ở đâu, còn nhận được bao nhiêu xe và việc giữ chỗ có được bảo đảm khi đến cổng hay không.

| Vấn đề ở phiên bản cũ | Ảnh hưởng | Cách xử lý |
|---|---|---|
| Vị trí lấy theo thứ tự và sơ đồ tự bổ sung tầng | Ghim có thể dịch chuyển, ô không có đường lên vẫn được tính | Lưu tọa độ cổng, duyệt lưới theo đường đi, bỏ tự sinh dữ liệu lúc chạy |
| Ép bãi thường có sơ đồ | Số chỗ trên bản đồ có thể khác số xe thực tế | Hai chế độ dùng chung cách tính suất đang giữ và xe đã vào |
| Lượt gửi và ô không liên kết, nhiều nơi ghi nhận cổng | Một xe có thể bị trừ hai lần hoặc được nhận khi đã đầy | Một dịch vụ ghi nhận, kiểm tra trong giao dịch, gán ô khi vào |
| Thiếu đặt trước và tra cứu bằng biển | Không bảo đảm chỗ, lộ thông tin lượt | OTP thử, quyền tra cứu theo D05, phục hồi theo số đã xác minh |
| Nhận diện ngẫu nhiên, tự kết thúc lượt để lâu | Demo thiếu căn cứ, có thể trả nhầm chỗ | OCR ảnh cục bộ, nhân viên xác nhận, đánh dấu lượt lâu để đối chiếu |

## Mô hình SQL Server

Giữ 7 bảng nghiệp vụ cũ. Dùng migration `NearbyReservations` và `UniqueReservationRequest`, thêm 1 bảng, cập nhật 2 bảng chính. Dùng SQL Server Express, xác thực Windows. Các thay đổi tại máy này chỉ nhắm đến `SmartParking_Local`.

| Bảng | Dữ liệu và ràng buộc |
|---|---|
| ParkingLots | UsesMap, Capacity, GateLatitude, GateLongitude, DemoLocation. Bãi theo lượt khai báo sức chứa, bãi có sơ đồ dùng số ô tiếp cận được. |
| ParkingSessions | Ticket ngẫu nhiên duy nhất cho từng lượt, SlotId tham chiếu ParkingMapCells khi đang đỗ, NeedsReview. Chỉ một lượt đang mở trên cùng ô hoặc cùng cặp bãi và biển. |
| Reservations | Liên kết bãi, mã yêu cầu chống gửi lặp, mã đặt, biển chuẩn hóa, khóa HMAC của số điện thoại, trạng thái, mốc UTC, mét, giây, dấu mô phỏng và SessionId duy nhất khi đã nhận xe. |
| ParkingMapCells | Giữ lưới, tình trạng bảo trì và trạng thái quan sát. Đối chiếu với SlotId của các lượt còn mở. Khi xe ra, xóa liên kết hiện tại. Chưa lưu lịch sử từng lần đổi ô. |
| PaymentTransactions | Tái dùng bảng hiện tại. Một báo giá có hạn 5 phút. Xác nhận lặp không tăng tiền đã thu. |

Không ghi tọa độ xe, ảnh OCR hay OTP vào bảng đặt. OTP demo trong bộ nhớ có hạn 3 phút, chờ 30 giây để gửi lại, tối đa 5 lần thử. Một số hoặc một biển chỉ có một suất HELD hoặc ARRIVED. Khi khởi động lại, yêu cầu OTP mới để lấy lại mã. Không thay khóa điện thoại tùy tiện vì mã tra cứu cũ phụ thuộc vào khóa này.

## Luồng vận hành

1. Chỉ đưa bãi đã duyệt lên trang khách. Tách điểm tìm kiếm với vị trí xe dùng để giữ. Lộ trình mẫu chỉ áp dụng cho cổng mẫu trong Development. Với cổng thực, sau khi người dùng đồng ý, dịch vụ tìm đường nhận vị trí xe và cổng. Nếu không tính được đường, vẫn cho xem thông tin.
2. Trong bản thử, dùng giới hạn 5.000 m và 900 giây. Thời hạn là số phút đi xe làm tròn lên cộng 5, giới hạn từ 10 đến 20 phút. Kiểm tra lại giờ mở và số suất trong giao dịch xác nhận.
3. Bãi thường lấy sức chứa trừ lượt PARKING, PAID và suất đang giữ. Bãi có sơ đồ tìm ô theo chiều rộng từ cổng, không đi xuyên ô đỗ, chỉ nối các dốc khớp tầng. Trừ ô bận, bảo trì, lượt chưa gán và suất giữ, tránh trừ hai lần. Trạng thái mâu thuẫn thì dừng nhận thêm.
4. Khi xe đến, đối chiếu biển với suất tại bãi. HELD chuyển sang ARRIVED nếu nhân viên đánh dấu đã đến. Sau hạn xử lý phải đối chiếu thủ công. Nếu xe chưa tới, HELD hết hiệu lực đúng hạn, trạng thái EXPIRED được ghi khi có giao dịch tiếp theo. Khi xác nhận vào, chuyển sang USED và mở lượt trong cùng giao dịch. Khách vãng lai có thể cung cấp SĐT để xem phí trên web.
5. Khóa giao dịch SQL dùng chung cho thao tác thay đổi sức chứa và thanh toán để bảo vệ suất cuối. Hướng triển khai này phù hợp quy mô đồ án. Trước khi mở rộng, đo tải, tối ưu truy vấn sơ đồ và tách phạm vi khóa theo bãi cùng khóa nhận dạng cần thiết.
6. Giữ chính sách cũ về thời gian miễn. Sau ngưỡng miễn tính từ lúc vào, áp trần theo từng chu kỳ 24 giờ. Xe đã trả vẫn giữ chỗ tới khi ra. Phí phát sinh sau hạn ra được tính lại.

## Chuyển đổi dữ liệu và khôi phục

- Sao lưu COPY_ONLY kèm CHECKSUM và chạy RESTORE VERIFYONLY trước thay đổi. Tệp trên máy ở thư mục sao lưu riêng của SQL Server. Dừng watcher, thử migration trên database độc lập rồi đối chiếu SQL trước khi áp dụng vào Local.
- Bãi mẫu số 1 có tầng thiếu đường nối. Dùng tạm chế độ theo lượt với 10 suất, tương ứng 10 ô tầng 1. Bảo toàn tất cả ô cũ. Bãi 2 và 3 dùng sơ đồ. Tọa độ 3 cổng được đánh dấu mẫu. Chủ bãi cần kiểm tra tọa độ thật trước khi sử dụng GPS.
- Nếu cần khôi phục, dừng ứng dụng và phục hồi bản sao lưu vào database riêng để đối chiếu. Giữ bản hiện tại nếu có giao dịch mới. Không chạy hạ migration tùy tiện vì sẽ mất mã lượt và lịch sử giữ suất. Khôi phục trên máy này cần phiên bản mã tương thích với 6 migration cũ.

## Hạng mục tiếp theo

Đối chiếu tọa độ và sức chứa thực, thử bộ ảnh đa dạng và thực hiện các thay đổi 003–012 theo [lộ trình](architecture.md). Áp dụng quy tắc mới cho lượt mới khi triển khai 008. Thanh toán và gia hạn trong đồ án đều là mô phỏng có đối soát.
