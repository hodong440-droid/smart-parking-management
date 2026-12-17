# Bộ kiểm thử nghiệm thu SmartParking

[Mục lục](README.md) · [Kết quả đã có của 001–002](acceptance-register.md) · [Ma trận quyền](permissions.md)

**48 ca theo tính năng và 5 kịch bản xuyên suốt**. Đối chiếu [kết quả bản demo](acceptance-register.md). D01 áp dụng cho lượt mới.

## Chuẩn bị

- Dùng database thử riêng trên SQL Server, không chạy ca ghi vào SmartParking_Local. Chụp trạng thái đầu và phục hồi giữa các ca. Dùng dữ liệu giả, ảnh tự tạo hoặc ảnh được phép sử dụng. Tắt kết nối thu tiền và gửi tin thật.
- Tạo chủ X sở hữu A thường 20 chỗ và B có sơ đồ, chủ Y sở hữu C. Mỗi bãi có nhân viên riêng. Thêm quản trị, nhân viên chưa phân bãi và một tài khoản khóa. Dùng hai cửa sổ độc lập để thử đồng thời.
- Bãi A mặc định 24/7, miễn 15 phút, 25.000đ/60 phút, trần 150.000đ, hạn ra 15 phút. B có ô B1, A2 tiếp cận được, một ô bảo trì và một tầng có dốc. Lưới lỗi dùng dữ liệu riêng. Điều chỉnh thông số theo từng ca.
- Dùng thời gian kiểm thử cố định khi kiểm tra biên. Tránh đổi giờ hệ điều hành. So sánh dữ liệu và giao diện trước sau, bao gồm trường hợp bị từ chối. Với các ca lặp, đảm bảo tổng số dòng, tiền và sức chứa không đổi ngoài kết quả lần đầu.

## Kiểm thử theo tính năng

| Mã | Nghiệp vụ | Cách thử | Kết quả cần đạt |
|---|---|---|---|
| TC-001-1 | Hiển thị bãi | Duyệt A, để B chờ duyệt. Ghi tọa độ A, duyệt rồi ẩn B, từ chối GPS. | Chỉ bãi hợp lệ xuất hiện, ghim A không dịch, còn tìm theo tên. |
| TC-001-2 | Công suất | 20 suất, 12 PARKING, 2 PAID và 3 HELD. Nhận một xe có mã rồi cho một xe ra. | Số còn nhận lần lượt 3, 3 và 4. Không trừ hai lần. |
| TC-001-3 | Lưới lỗi | 10 ô có 3 bận, 1 bảo trì và 1 cô lập riêng biệt, giữ 2 suất. Nhập lại lưới sai. | Còn 3. Lưới sai không ghi đè. Khởi động hai lần giữ nguyên dữ liệu. |
| TC-002-1 | Giới hạn | Thử 5.000 m và 900 giây, sau đó tăng riêng 1 m hoặc 1 giây. | Đúng giới hạn giữ 20 phút. Hai trường hợp còn lại bị từ chối. |
| TC-002-2 | Tranh suất cuối | Hai điện thoại và hai biển khác nhau cùng xác nhận một suất. Thử lại mã yêu cầu thắng. | Đúng một bản ghi, cùng mã và hạn khi gửi lại. |
| TC-002-3 | Hạn và OTP | Sai OTP, dùng lại OTP, lấy lại qua OTP mới rồi hủy hai lần. | Chỉ OTP hợp lệ cho phép khôi phục. Hạn không đổi, số còn nhận chỉ tăng một. |
| TC-002-4 | Hạn tại cổng | Dựng hai suất riêng có hạn 09 giờ 12. Đánh dấu đến trước hạn 1 giây và đúng hạn. | Trước hạn được ARRIVED, đúng hạn bị từ chối. Không trả suất ARRIVED tự động. |
| TC-002-5 | Điểm tìm kiếm | Khách kéo điểm đến gần bãi trong khi xe cách 10 km hoặc bãi sắp đóng. | Xem được thông tin nhưng chưa đủ điều kiện giữ. Không dùng đường thẳng thay lộ trình. |
| TC-003-1 | [AC-01 · Đăng nhập đúng phạm vi](003-access-control/spec.md) | Thử cookie trước và sau khóa, đổi vai trò và đăng xuất. | STAFF được phân bãi A đăng nhập đúng thì tới trang cổng A. Yêu cầu trang quản trị bị từ chối. |
| TC-003-2 | [AC-02 · Đăng nhập đúng phạm vi](003-access-control/spec.md) | Thử cookie trước và sau khóa, đổi vai trò và đăng xuất. | Khóa tài khoản khi đang đăng nhập thì yêu cầu nội bộ tiếp theo không đọc được dữ liệu. |
| TC-003-3 | [AC-03 · Đổi và cấp lại mật khẩu](003-access-control/spec.md) | Dùng tài khoản thử cũ và mới, đối chiếu thông báo, cookie và quyền sau thay đổi. | Khi sửa tên, điện thoại, gửi kèm vai trò khác thì vai trò vẫn giữ nguyên. |
| TC-003-4 | [AC-04 · Đổi và cấp lại mật khẩu](003-access-control/spec.md) | Dùng tài khoản thử cũ và mới, đối chiếu thông báo, cookie và quyền sau thay đổi. | Sau khi cấp lại, phiên cũ hết quyền và thông báo không chứa mật khẩu. |
| TC-004-1 | [AC-01 · Đăng ký và duyệt](004-lot-management/spec.md) | Thử bãi thường, bãi sơ đồ sai và đường đi PENDING → REJECTED → PENDING → APPROVED. | Bãi thường đủ 20 suất không có sơ đồ gửi thành công ở PENDING, chưa hiển thị công khai. |
| TC-004-2 | [AC-02 · Đăng ký và duyệt](004-lot-management/spec.md) | Thử bãi thường, bãi sơ đồ sai và đường đi PENDING → REJECTED → PENDING → APPROVED. | Hồ sơ bị từ chối không thể công khai bằng thao tác mở khóa. Sửa và gửi lại phải qua duyệt. |
| TC-004-3 | [AC-03 · Tạm khóa an toàn](004-lot-management/spec.md) | Thử khóa đồng thời với đặt và kiểm tra màn hình cổng, mã khách, số suất trước và sau xử lý. | Đang có một xe và hai suất, khóa bãi thì xác nhận OTP đang dở không tạo thêm suất, xe đã trả được ra. |
| TC-004-4 | [AC-04 · Tạm khóa an toàn](004-lot-management/spec.md) | Thử khóa đồng thời với đặt và kiểm tra màn hình cổng, mã khách, số suất trước và sau xử lý. | Hai suất xuất hiện trong danh sách cần xử lý. Nhân viên xác nhận kết quả từng suất và không ghi nhận xe vào khi bãi đang khóa. |
| TC-005-1 | [AC-01 · Phân công](005-staff-shifts/spec.md) | Thử chuyển hợp lệ, sai chủ, vượt hạn mức và gửi từ trang cũ. | Chuyển A sang B thành công thì yêu cầu tiếp theo ở A không ghi được, lượt cũ vẫn thuộc A. |
| TC-005-2 | [AC-02 · Phân công](005-staff-shifts/spec.md) | Thử chuyển hợp lệ, sai chủ, vượt hạn mức và gửi từ trang cũ. | Chuyển sang bãi khác chủ hoặc đã đầy hạn mức bị từ chối, giữ nguyên phân công. |
| TC-005-3 | [AC-03 · Bàn giao giữa các ca](005-staff-shifts/spec.md) | Dựng dữ liệu sát cả ba mốc và qua nửa đêm, kiểm tra số lượt và số tiền. | Xe vào 21 giờ 59 vẫn hiển thị lúc 22 giờ và không tạo lượt mới. |
| TC-005-4 | [AC-04 · Bàn giao giữa các ca](005-staff-shifts/spec.md) | Dựng dữ liệu sát cả ba mốc và qua nửa đêm, kiểm tra số lượt và số tiền. | Giao dịch lúc 05 giờ 59 nằm ở ca đêm. Đúng 06 giờ chuyển sang ca sáng, không cộng hai lần. |
| TC-006-1 | [AC-01 · Đọc và xác nhận](006-gate-ocr/spec.md) | Đo đúng toàn biển, sai, bỏ sót và thời gian trên ảnh một dòng, hai dòng, mờ và ảnh âm tính. | Ảnh 37A-123.45 cho phép đối chiếu 37A12345. Bấm đã đến vẫn còn ảnh. Sửa biển phải ghi lý do. |
| TC-006-2 | [AC-02 · Đọc và xác nhận](006-gate-ocr/spec.md) | Đo đúng toàn biển, sai, bỏ sót và thời gian trên ảnh một dòng, hai dòng, mờ và ảnh âm tính. | Từ chối camera hoặc ảnh không có biển thì không tự điền dữ liệu giả hay tạo lượt. |
| TC-006-3 | [AC-03 · Nhận và trả xe](006-gate-ocr/spec.md) | Thử xe vãng lai, có hẹn, sai bãi, trùng biển và xe đã trả quá hạn ra. | Mã khác bãi hoặc không khớp biển không sinh lượt. Gửi đúng hai lần chỉ có một lượt đang mở. |
| TC-006-4 | [AC-04 · Nhận và trả xe](006-gate-ocr/spec.md) | Thử xe vãng lai, có hẹn, sai bãi, trùng biển và xe đã trả quá hạn ra. | Xe chưa đủ phí bị giữ trạng thái. Khi đủ điều kiện ra, trả ô đúng một lần dù gửi lặp. |
| TC-007-1 | [AC-01 · Dẫn đường khi tới bãi](007-indoor-map/spec.md) | Dùng sơ đồ có hai tầng và một ô cô lập. Đổi 2D/3D, kiểm tra tầng đích và dữ liệu SQL. | Lượt đã gán A2 mở từ kết quả tra phí đã xác minh thì tuyến mô phỏng kết thúc tại A2 dù ô đã được giữ cho xe này. |
| TC-007-2 | [AC-02 · Dẫn đường khi tới bãi](007-indoor-map/spec.md) | Dùng sơ đồ có hai tầng và một ô cô lập. Đổi 2D/3D, kiểm tra tầng đích và dữ liệu SQL. | Tầng thiếu dốc hoặc ô bị cô lập không được gợi ý. Bãi thường không mở sơ đồ giả. |
| TC-007-3 | [AC-03 · Đổi ô và bảo trì](007-indoor-map/spec.md) | Gửi đồng thời hai lệnh đổi và lệnh bảo trì, xác nhận số suất từ /Home/Capacity. | Đổi B1 sang A2 trả B1, gán A2 và giữ nguyên suất còn nhận. |
| TC-007-4 | [AC-04 · Đổi ô và bảo trì](007-indoor-map/spec.md) | Gửi đồng thời hai lệnh đổi và lệnh bảo trì, xác nhận số suất từ /Home/Capacity. | Hai xe cùng chọn một ô thì chỉ một xe thành công. Ô đã gán hoặc bảo trì không được đánh dấu trống tùy ý. |
| TC-008-1 | [AC-01 · Xem phí minh bạch](008-fees-payments/spec.md) | So sánh giá tại cổng, màn hình khách và báo giá với bảng ví dụ D01, thêm lượt cũ. | Miễn 15 phút, đơn vị 60 phút giá 25.000đ. 15 phút miễn hoàn toàn, 65 và 75 phút đều 25.000đ. 75 phút 1 giây là 50.000đ. |
| TC-008-2 | [AC-02 · Xem phí minh bạch](008-fees-payments/spec.md) | So sánh giá tại cổng, màn hình khách và báo giá với bảng ví dụ D01, thêm lượt cũ. | Với trần 150.000đ, ở 24 giờ 1 phút tính 175.000đ. Đổi giá bãi sau khi vào không làm đổi giá đã lưu của lượt mới. |
| TC-008-3 | [AC-03 · Thanh toán mô phỏng và đối soát](008-fees-payments/spec.md) | Thử nhấn hai lần, báo giá hết hạn, thiếu giao dịch, trả bổ sung và qua thời hạn ra. | Báo giá đang hiệu lực được xác nhận hai lần chỉ tạo một khoản COMPLETED. Báo giá quá hạn chưa trả bị từ chối. |
| TC-008-4 | [AC-04 · Thanh toán mô phỏng và đối soát](008-fees-payments/spec.md) | Thử nhấn hai lần, báo giá hết hạn, thiếu giao dịch, trả bổ sung và qua thời hạn ra. | Lượt có 50.000đ đã trả nhưng chỉ truy được 25.000đ giao dịch thành công phải báo chênh 25.000đ, không tự cộng bù. |
| TC-009-1 | [AC-01 · Xem hoạt động bãi](009-reporting/spec.md) | So sánh kết quả lọc theo bãi, toàn chủ, toàn hệ thống và quyền nhân viên. | Bãi thường 20 chỗ có 12 PARKING, 2 PAID, 3 suất giữ. Báo cáo hiện 14 xe trong bãi và 3 suất có thể nhận. |
| TC-009-2 | [AC-02 · Xem hoạt động bãi](009-reporting/spec.md) | So sánh kết quả lọc theo bãi, toàn chủ, toàn hệ thống và quyền nhân viên. | Chủ sở hữu A truy vấn bãi của B không nhận tổng, chi tiết hoặc tên khách của B. |
| TC-009-3 | [AC-03 · Doanh thu đúng kỳ](009-reporting/spec.md) | Dựng giao dịch qua mốc ngày, ca trực và phân trang, so số tiền theo mã giao dịch với báo cáo. | Một xe trả 25.000đ trước nửa đêm và 10.000đ sau nửa đêm thì hai ngày lần lượt ghi 25.000đ và 10.000đ. |
| TC-009-4 | [AC-04 · Doanh thu đúng kỳ](009-reporting/spec.md) | Dựng giao dịch qua mốc ngày, ca trực và phân trang, so số tiền theo mã giao dịch với báo cáo. | Có 25 giao dịch hoàn tất cùng ngày thì tổng gồm đủ 25 dù trang đầu chỉ hiện 20. Gia hạn gói không góp vào tổng phí xe. |
| TC-010-1 | [AC-01 · Xem và gia hạn](010-service-plans/spec.md) | Thử hạn còn, hết hạn, cuối tháng, hai lần bấm và gói vừa bị ẩn. | Gói còn hạn đến 15/03/2027, kỳ tháng, gia hạn 2 kỳ thì hạn mới là 15/05/2027. Gửi lại cùng yêu cầu giữ nguyên hạn và chỉ có một chứng từ. |
| TC-010-2 | [AC-02 · Xem và gia hạn](010-service-plans/spec.md) | Thử hạn còn, hết hạn, cuối tháng, hai lần bấm và gói vừa bị ẩn. | Nếu gói bị ẩn hoặc giá thay đổi sau lúc xem, yêu cầu xác nhận lại, không tự ghi thu. |
| TC-010-3 | [AC-03 · Đối soát gói](010-service-plans/spec.md) | Kiểm tra chỉnh hạn, gia hạn cùng bãi, đối chiếu người thao tác và tổng tiền độc lập với báo cáo 009. | Điều chỉnh ngày hết hạn bằng quyền quản trị sinh dòng điều chỉnh không tính tiền, giữ được lịch sử hạn trước và sau. |
| TC-010-4 | [AC-04 · Đối soát gói](010-service-plans/spec.md) | Kiểm tra chỉnh hạn, gia hạn cùng bãi, đối chiếu người thao tác và tổng tiền độc lập với báo cáo 009. | Nếu hạn hiện tại khác hạn cuối được ghi sổ thì đưa vào danh sách chênh. Gói cũ chưa có sổ được đánh dấu số dư đầu kỳ. |
| TC-011-1 | [AC-01 · Quản trị đúng đối tượng](011-admin-audit/spec.md) | Thử sai đối tượng và đúng đối tượng, đối chiếu sự kiện với thay đổi dữ liệu. | Tự khóa bị chặn. Từ chi tiết bãi A gửi người không liên quan thì không có thay đổi tài khoản. |
| TC-011-2 | [AC-02 · Quản trị đúng đối tượng](011-admin-audit/spec.md) | Thử sai đối tượng và đúng đối tượng, đối chiếu sự kiện với thay đổi dữ liệu. | Khóa đúng đối tượng thì trạng thái và sự kiện cùng được lưu. Màn hình không hiện mật khẩu. |
| TC-011-3 | [AC-03 · Truy vết](011-admin-audit/spec.md) | Kiểm tra quyền lọc, dữ liệu nhạy cảm và tình huống giao dịch bị hoàn tác. | Đổi giá bãi có sự kiện chứa giá trước và sau, tác nhân và giờ. Chủ khác không xem được. |
| TC-011-4 | [AC-04 · Truy vết](011-admin-audit/spec.md) | Kiểm tra quyền lọc, dữ liệu nhạy cảm và tình huống giao dịch bị hoàn tác. | Giao dịch bị hoàn tác không có sự kiện thành công. Tìm theo mã liên kết không làm lộ thông tin xác thực. |
| TC-012-1 | [AC-01 · Bãi tạm khóa và khách đã đến](012-exceptions/spec.md) | Khóa khi có HELD, ARRIVED, PARKING và PAID, thử xử lý lặp và kiểm tra điều kiện ra. | HELD trước lúc khóa hiện trong danh sách. Nhân viên có thể ghi nhận không tiếp nhận, hủy suất với lý do. Khi hết hạn trước xử lý, không hoàn thêm suất. |
| TC-012-2 | [AC-02 · Bãi tạm khóa và khách đã đến](012-exceptions/spec.md) | Khóa khi có HELD, ARRIVED, PARKING và PAID, thử xử lý lặp và kiểm tra điều kiện ra. | ARRIVED quá hạn vẫn chiếm suất. Chỉ giải phóng sau khi xác minh chưa vào. Xử lý cùng sự cố hai lần không đổi số chỗ lần hai. |
| TC-012-3 | [AC-03 · Mâu thuẫn và mất kết nối](012-exceptions/spec.md) | Mô phỏng mất phản hồi sau commit và hai nhân viên xử lý cùng trường hợp. Kiểm tra số giao dịch và ô trước sau. | Xe ở quá ngưỡng được gắn NeedsReview khi tác vụ chạy. Xe vẫn chiếm chỗ và có thể hoàn tất đúng quy trình. |
| TC-012-4 | [AC-04 · Mâu thuẫn và mất kết nối](012-exceptions/spec.md) | Mô phỏng mất phản hồi sau commit và hai nhân viên xử lý cùng trường hợp. Kiểm tra số giao dịch và ô trước sau. | Mất phản hồi sau khi máy chủ đã ghi giữ suất hoặc thanh toán, thử lại trả kết quả cũ hoặc cho phép tra cứu mà không tạo bản ghi thứ hai. |

## Kịch bản xuyên suốt

| Mã | Luồng | Bằng chứng cần thu |
|---|---|---|
| E01 | Khách giữ B, OTP, đến cổng, OCR, xác nhận, đổi B1 sang A2, xem đường, trả phí, ra. | Còn N → N−1 khi giữ, không đổi khi vào, đổi ô, trả tiền, trở về N khi ra. Một mã đặt liên kết một lượt. |
| E02 | Vãng lai vào A, không có ô, ở 65 phút, trả mô phỏng, ra. | Không phát sinh Reservations, SlotId trống, một giao dịch. Lượt cũ 50.000đ, lượt mới D01 là 25.000đ. |
| E03 | Khóa bãi khi đang có HELD, ARRIVED, PARKING và PAID. Một khách đang nhập OTP. | Từ chối khách mới. Nhân viên giải quyết hai suất, xe đang gửi được ra. Đối chiếu từng mốc với D03. |
| E04 | Trả tiền qua nửa đêm, gửi lại xác nhận và gia hạn gói cùng ngày. | Hai khoản xe nằm đúng ngày, không nhân đôi, khoản gói ở sổ riêng. Đối chiếu với nhật ký. |
| E05 | Mất mạng sau ghi, tải lại, thay đổi quyền và thử thao tác từ trang cũ. | Lấy lại mã theo OTP, không cấp quyền sai và không tạo thêm suất. Không có bí mật trong bằng chứng. |

## Kiểm tra bổ sung

1. Chạy [kiểm tra nhanh](#c02) từ gốc. Thử SQL đồng thời và trình duyệt riêng theo #9.
2. Kiểm thử chéo mọi dòng của [ma trận quyền](permissions.md). Kiểm tra trải nghiệm với bàn phím, màn hình nhỏ, dữ liệu rỗng, mất GPS, mất camera và lỗi mạng theo [quy chuẩn UI](ui.md).
3. Đánh giá OCR trên ảnh đã có đáp án, cùng bộ biển chụp qua webcam và ảnh âm tính. Ghi số mẫu, số đúng toàn biển sau chuẩn hóa, đọc sai, không đọc được, nhận nhầm trên ảnh âm tính và thời gian xử lý trung vị. Không tính kết quả nhân viên đã sửa vào tỷ lệ OCR. Ghi riêng từng điều kiện ánh sáng.
4. So migration từ database trống và bản thử mô phỏng dữ liệu cũ. So số bãi, lượt, ô, tiền đã thu và bản ghi trùng. Kiểm tra khởi động lại hai lần không tự nạp thêm dữ liệu.

## Mẫu nhật ký chạy

Mỗi lần chạy lưu riêng theo phiên bản ứng dụng và ngày. Dùng Đạt, Không đạt, Chưa chạy hoặc Bị chặn. Không ghi OTP, QR, mật khẩu hay dữ liệu cá nhân.

| Ca | Phiên bản và môi trường | Đầu vào đã ẩn danh | Kết quả thực tế | Trạng thái | Bằng chứng hoặc lỗi |
|---|---|---|---|---|---|
| E01 | Chưa chạy đợt này | Bộ B | Chưa ghi nhận | Chưa chạy | Chờ nghiệm thu |

<a id="c02"></a>
## C02 · Kiểm tra nhanh trước khi hợp nhất

Dùng Node.js theo [.node-version](../.node-version) và .NET SDK theo [global.json](../global.json). CI cài bản SDK ghi trong tệp. Máy cá nhân được phép dùng bản vá mới hơn trong cùng dải SDK. Lần đầu cần kết nối NuGet để khôi phục gói.

```powershell
node tests/check.cjs
```

[Lệnh kiểm tra](../tests/check.cjs) kiểm tra cú pháp các tệp JS, CJS, MJS trong wwwroot/js và tests, chạy bộ đánh giá ô đỗ và cổng bằng dữ liệu giả, build Release qua Rules.csproj có tham chiếu ứng dụng rồi chạy các quy tắc trong bộ nhớ. Khi lỗi, lệnh dừng với mã thoát khác 0. Kiểm tra cú pháp không bao gồm JavaScript nhúng trong Razor.

[Workflow](../.github/workflows/checks.yml) chạy trên Ubuntu cho mỗi Pull Request khi mở, mở lại hoặc cập nhật và khi đẩy vào main. Xem kết quả trong mục Checks của PR. Không cần khóa bí mật, SQL Server, quyền camera hay trình duyệt. Không dùng kết quả này để xác nhận độ chính xác thực địa.

### Kiểm thử riêng theo #9

Dùng `npm ci --prefix tests --ignore-scripts` để cài Playwright theo tệp khóa khi kiểm tra trên Edge đã cài. Dùng dotnet-ef 10.0.8 cho migration thử. Chỉ chạy các kịch bản SQL trên database tách biệt. Không đưa cấu hình cá nhân vào Git.

### Bằng chứng ngày 17/12/2026

[Issue #22](https://github.com/hodong440-droid/smart-parking-management/issues/22) · [PR #23](https://github.com/hodong440-droid/smart-parking-management/pull/23)

- [Ca lỗi có chủ ý](https://github.com/hodong440-droid/smart-parking-management/actions/runs/49952687809) trên nhánh thử dừng tại dòng 2 của tests/c02-failure.cjs, mã thoát 1. Đã loại bỏ tệp thử trước khi hợp nhất.
- Bản sạch trên Windows đạt 30 tệp JavaScript, bộ đánh giá ngoại tuyến và 101 quy tắc. Release không có lỗi hay cảnh báo. Đã xác nhận cài được Playwright 1.56.1 từ tệp khóa.
