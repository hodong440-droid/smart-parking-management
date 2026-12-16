# 002 · Giữ một suất khi ô tô gần đến bãi

**Đang nghiệm thu bản demo 15/12/2026** · [Kết quả kiểm tra](../acceptance-register.md) · Phụ thuộc [001 · Bản đồ và sức chứa](../001-lot-availability/spec.md).

**Đã chốt.** Khách đi ô tô không cần tài khoản. Gợi ý bãi và thời hạn theo hành trình. Xác minh số điện thoại qua OTP mô phỏng, chuẩn bị để thay bằng SMS thật. Khách giữ một suất chung cho bãi. Khi xe đến, bãi có sơ đồ mới gợi ý vị trí.

**Đề xuất để thử nghiệm.** Các con số dưới đây là thông số demo có thể điều chỉnh. Phạm vi đầu tiên là giữ ngay khi gần đến bãi. Đặt lịch cho ngày hoặc giờ tương lai cần chính sách riêng.

## 1. Khách xem bãi gần nơi muốn đến

Tách điểm khách muốn đỗ gần với vị trí ô tô hiện tại. Ví dụ khách tìm bãi gần quảng trường khi còn cách quảng trường 10 km. Hệ thống có thể gợi ý các bãi quanh quảng trường ngay nhưng phải tính điều kiện giữ từ vị trí xe đến đúng cổng của từng bãi.

- Hiển thị tên bãi, giá, số suất còn nhận, quãng đường lái xe, số phút ước tính tới cổng và hạn giữ dự kiến. Đề xuất bãi có thể nhận khách với thời gian đến ngắn nhất trong khu vực đã tìm. Nếu bằng nhau, ưu tiên đường ngắn hơn rồi đến số suất còn nhiều hơn. Có thể đổi sang sắp xếp theo quãng đường.
- Chỉ tính hành trình từ vị trí khách cho phép lấy tại thời điểm kiểm tra. Không cần theo dõi liên tục. Điểm tìm kiếm, ghim kéo tay và đường thẳng chỉ hỗ trợ xem bản đồ. Không dùng chúng thay cho lộ trình lái xe để xác nhận giữ.
- Khi GPS, vị trí cổng hoặc lộ trình không dùng được, vẫn cho xem bãi và giá, nêu lý do chưa thể giữ và cho thử lại. Buổi trình diễn có thể dùng điểm xuất phát và lộ trình mẫu được ghi rõ “Mô phỏng”. Không trộn với dữ liệu vận hành.

## 2. Điều kiện và thời hạn đề xuất

| Điều kiện | Chính sách thử nghiệm |
|---|---|
| Khoảng cách | Tối đa 5.000 m theo đường ô tô đến cổng |
| Thời gian di chuyển | Tối đa 900 giây theo lộ trình hiện tại |
| Khả năng tiếp nhận | Bãi đã duyệt, đang nhận xe, còn suất đã xác minh và nhận xe đến hết hạn giữ dự kiến |
| Thời gian giữ | Làm tròn lên số phút chạy xe, cộng 5 phút dự phòng, tối thiểu 10 phút, tối đa 20 phút |
| Điểm bắt đầu | Máy chủ xác nhận giữ thành công sau OTP và kiểm tra lại điều kiện |
| Điểm kết thúc | Đúng thời điểm hết hạn, suất được trả nếu chưa được ghi nhận đến cổng |

So ngưỡng bằng mét và giây trước khi làm tròn để hiển thị. Khi ngoài phạm vi, cho chỉ đường và kiểm tra lại khi gần hơn. Khi đã giữ, giờ hết hạn cố định. Xem lại bản đồ, gửi lại OTP, tắt trình duyệt hoặc mất GPS không làm thay đổi hạn. Chưa tính phí gửi xe trong lúc đang giữ.

| Ví dụ giả định tại 09:00 | Đường đến cổng | Thời gian | Kết quả nếu còn suất |
|---|---:|---:|---|
| Bãi A gần nhưng đường vòng | 1,2 km | 12 phút | Giữ đến 09:17 |
| Bãi B đi thẳng | 2,4 km | 7 phút | Đến nhanh hơn A, giữ đến 09:12 |
| Bãi C sát vị trí xe | 0,4 km | 2 phút | Giữ đến 09:10 |
| Bãi D đang ùn đường | 3,0 km | 18 phút | Chỉ đường, chưa giữ |

Các ví dụ là lựa chọn độc lập. Khách chỉ có một suất giữ hiệu lực tại một thời điểm cho cùng số điện thoại hoặc cùng biển số đã chuẩn hóa.

## 3. Xác minh, xác nhận và lấy lại mã

1. Khách chọn bãi, nhập biển ô tô và số điện thoại. Trình bày thời hạn dự kiến, điều kiện hủy và thông báo rõ chưa giữ suất trong khi chờ OTP.
2. Màn hình demo hiển thị mã thử, ghi rõ không gửi SMS. Mã có hạn, chỉ dùng một lần cho đúng số và mục đích. Mã mới thay thế mã cũ. Giới hạn số lần thử và gửi lại. Khi tích hợp SMS, chỉ thay cách chuyển mã. Ẩn hoàn toàn phần hiển thị mã thử ngoài môi trường demo.
3. Sau khi xác minh, khách xem lại bãi, biển số, thời lượng rồi bấm giữ. Máy chủ tính lại điều kiện và số suất. Nếu thời lượng hoặc bãi thay đổi, khách xác nhận lại. Nếu hết chỗ, đề xuất bãi khác và không tạo yêu cầu giữ thay thế tự động.
4. Xác nhận thành công cấp mã riêng và QR tương ứng kèm hạn tuyệt đối, đếm ngược và nút hủy. QR không chứa trực tiếp số điện thoại hoặc vị trí GPS. Khách mở lại trên thiết bị khác bằng số điện thoại và OTP mới. Chỉ hiển thị thông tin thuộc số đã xác minh, giữ nguyên hạn.
5. Khi cùng khách bấm xác nhận hai lần hoặc mất kết nối rồi thử lại, trả đúng kết quả đã tạo. Hai khách cùng yêu cầu suất cuối thì chỉ một người có thể nhận xác nhận thành công.

## 4. Xe đến, xe muộn và sức chứa

| Trạng thái | Ảnh hưởng đến số suất còn nhận | Chuyển tiếp |
|---|---|---|
| Đang xem hoặc chờ OTP | Không trừ | Xác nhận thành công mới giữ |
| Đang giữ | Trừ 1 tại bãi, chưa gán ô | Khách hủy, hết hạn hoặc nhân viên xác nhận xe đến |
| Đã đến cổng | Vẫn trừ 1 | Đối chiếu đúng bãi và biển đọc từ webcam. Đề xuất dành tối đa 3 phút xử lý từ lúc xác nhận đến, không rút ngắn hạn gốc |
| Đã vào | Thay suất giữ bằng lượt gửi trong cùng thao tác, tổng sức chứa khả dụng giữ nguyên | Tính phí từ lúc xác nhận qua cổng. Xe đã trả tiền vẫn được tính cho đến lúc ra |
| Đã hủy hoặc hết hạn | Trả đúng 1 suất | Mã cũ không còn bảo đảm chỗ. Xe đến muộn có thể vào như khách vãng lai nếu còn chỗ |

- Thời điểm đến do cổng ghi nhận với mã hợp lệ trước hạn. GPS gần cổng không tự chuyển trạng thái. Nếu quá thời hạn xử lý tại cổng mà chưa rõ xe đã vào hay chưa, cảnh báo nhân viên đối chiếu, không tự cấp trùng suất. Nếu xác nhận xe chưa vào và đã hết hạn thì trả suất.
- Nhận diện sai hoặc ảnh mờ thì nhân viên đối chiếu thủ công, ghi lại lý do điều chỉnh. Không cấp chi tiết lượt chỉ dựa trên biển số. Khi nhận xe, suất đúng bãi và biển được dùng tự động. Lượt lấy khóa SĐT từ suất. Khách vãng lai không bắt buộc khai số hoặc nhận vé.
- Bãi thường theo dõi tổng lượt. Bãi có sơ đồ gợi ý ô khả dụng có đường đi ngắn từ cổng, loại ô bảo trì, đang bận hoặc đã gợi ý cho xe đang vào. Nếu ô đổi trạng thái, gợi ý lại. Việc gán hoặc đổi ô không trừ sức chứa lần nữa.
- Nếu trạng thái thực tế mâu thuẫn với số suất đã cam kết, nhân viên cần giải quyết ngoại lệ và dừng nhận thêm cho đến khi xác minh. Không tự hủy lượt đã có.

## Liên kết với quy định tạm khóa

Khi bãi bị tạm khóa, ngừng xác nhận mới và tiếp nhận xe vào. Giữ nguyên quyền thanh toán, trả xe. Nhân viên xử lý từng suất theo [D03](../decisions.md) và [012](../012-exceptions/spec.md).

## 5. Nghiệm thu dự kiến

| Mã | Thử nghiệm | Kết quả cần đạt |
|---|---|---|
| AC-01 | Chỉ so A và B khi đều còn chỗ | A gần hơn, B đến nhanh hơn, gợi ý B. Khi B đầy thì gợi ý A |
| AC-02 | 5.000 m và 900 giây, sau đó vượt riêng từng ngưỡng 1 m hoặc 1 giây | Trường hợp đúng ngưỡng được giữ 20 phút. Cả hai trường hợp vượt ngưỡng đều chưa được giữ |
| AC-03 | Lộ trình 120 giây, 301 giây, 720 giây | Thời lượng giữ lần lượt 10, 11, 17 phút |
| AC-04 | GPS bị từ chối hoặc lỗi tìm đường | Vẫn tìm kiếm được. Không cấp suất bằng khoảng cách đường thẳng |
| AC-05 | OTP sai, hết hạn hoặc dùng lại | Không tạo suất, không lộ dữ liệu đặt chỗ. Demo không gửi SMS |
| AC-06 | Hai khách xác minh cùng lúc khi còn một suất | Chỉ một xác nhận thành công. Thử lại cùng yêu cầu không trừ thêm |
| AC-07 | Tìm lại QR bằng OTP, tải lại trang, hủy hai lần | Cùng đặt chỗ, cùng hạn, chỉ giải phóng một lần |
| AC-08 | Giữ lúc 09:00, hạn 09:12. So thời điểm ghi nhận 09:11:59 và 09:12:00 | Trường hợp đầu được xử lý tại cổng. Trường hợp sau đã hết hạn nếu chưa có ghi nhận trước đó |
| AC-09 | Bãi còn 3 suất, giữ 1, xác nhận đến, vào, gán ô, trả phí, ra | Số còn nhận lần lượt 3 → 2 → 2 → 2 → 2 → 2 → 3 |
| AC-10 | Sai bãi, biển không khớp hoặc đã nhận xe trước đó | Không tự tạo lượt mới, không chuyển suất sang bãi khác. Có thông báo xử lý |
| AC-11 | Khách tìm điểm đến gần bãi nhưng xe thực tế còn cách 10 km | Gợi ý vị trí và chỉ đường, không cho giữ bằng điểm tìm kiếm |
| AC-12 | Bãi sắp dừng nhận xe trước hạn giữ, hoặc mất chỗ trong khi chờ OTP | Từ chối trước khi tạo suất và đề xuất lựa chọn khác |

## Giai đoạn A · 16/12/2026

Khi khách giữ suất từ trang chủ, gửi phiên bản thông tin bãi để đối chiếu lại lúc ghi. Nếu thay đổi thì yêu cầu khách xem lại. Xe đã đến đúng giờ có thể được xử lý đến trước hạn đối chiếu khi bãi vẫn được duyệt. Xem [A2–A3](../phase-a.md).
