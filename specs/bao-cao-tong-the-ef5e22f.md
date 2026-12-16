# SmartParking · Báo cáo rà soát tổng thể

**15/12/2026 · Phiên bản ef5e22f · SQL Server SmartParking_Local · Phạm vi đồ án quản lý nhiều bãi ô tô**

## 1. Kết luận điều hành

**Đúng hướng, đủ để trình diễn có chuẩn bị. Chưa nên nghiệm thu toàn bộ hoặc vận hành với khách thật.** Hệ thống đã nối được tìm bãi, giữ suất, tiếp nhận, tính phí và trả xe. Rủi ro lớn nhất khi trình diễn là khách đã giữ chỗ nhưng đến cổng không được nhận, cùng với số liệu giữa màn hình và sổ thu chưa dễ giải thích.

| Chỉ số | Kết quả | Cách hiểu |
|---|---|---|
| Công việc trong 12 đặc tả | 55/59 · 93,2% | Đếm ô đã đánh dấu. Không tính độ khó, việc chung và phát hiện mới. |
| Nghiệm thu demo | 47/53 · 88,7% | 6 ca một phần. Kết quả lưu ở d2065c5, trước lần đổi trang chủ. |
| Kiểm tra lại lần này | 55/55 quy tắc | Build Release 0 lỗi, 0 cảnh báo. Không thay thế 53 ca nghiệm thu. |
| Dữ liệu Local | 3 bãi · 4 xe · 4 lượt | 14 migration. Cả 3 cổng là vị trí mẫu. |
| Kiểm tra giao diện trước đây | 4 trang × 6 độ rộng | Trang chủ, giới thiệu, bảng giá và bản đồ trên Edge. Chưa thay thế thử trên điện thoại thật. |

**Quyết định đề xuất**. Dành đợt kế tiếp cho tính nhất quán của giờ, giá và suất giữ, sau đó là đối soát và nghiệm thu. Chưa cần viết lại kiến trúc, thay database hay mở thêm vai trò.

**Phạm vi kiểm tra.** Đọc đặc tả, mã xử lý và giao diện, đối chiếu số liệu tổng hợp bằng truy vấn chỉ đọc, biên dịch Release và chạy tests/Rules. Ứng dụng tiếp tục dừng. Không bật webcam, không thử nghiệm tấn công, không chạy lại các luồng ghi dữ liệu hoặc xác nhận chất lượng ngoài thực địa. Các rủi ro suy ra từ mã được ghi riêng với số liệu quan sát trực tiếp.

## 2. Đối chiếu 12 nhóm yêu cầu

| Nhóm | Task | Đã có | Khoảng trống cần chú ý |
|---|---|---|---|
| 001 · Tìm bãi | 7/8 | Tìm, lọc, ghim cổng, giá và số suất theo hai loại bãi | Cần khảo sát cổng và đồng bộ trạng thái giữa các trang. |
| 002 · Giữ suất | 9/11 | Khách không cần tài khoản, OTP, mã đặt, lấy lại, hủy, tránh tranh suất | Chưa kiểm chứng đường thực và độ chính xác OCR. Giờ bãi có thể đổi sau khi đặt. |
| 003 · Tài khoản | 4/4 | Đăng nhập riêng, thu hồi phiên, phân quyền theo bãi | Cần kiểm tra thêm trước khi đưa lên Internet. |
| 004 · Quản lý bãi | 4/4 | Duyệt, từ chối, gửi lại, tạm khóa, giải quyết suất cũ và cho xe ra | Kiểm tra giờ và biểu giá khi tạo, sửa, duyệt. |
| 005 · Nhân viên | 4/4 | Chuyển bãi và báo cáo ba ca | Ca là nhãn báo cáo. Chưa diễn tập trọn lượt qua 22 giờ. |
| 006 · Cổng và OCR | 3/4 | Ảnh, webcam, nhập tay, lý do sửa, xác nhận thủ công | Chưa có tập ảnh thật có đáp án. Chưa đo lỗi theo điều kiện ánh sáng. |
| 007 · Sơ đồ | 4/4 | Tìm đường, gán và đổi ô, dự phòng 2D | Phân biệt ô bận thủ công với ô có xe đã ghi nhận. |
| 008 · Phí | 4/4 | Chốt giá khi vào, thu tại cổng, thanh toán mô phỏng, báo giá 5 phút | Cần thông báo nếu giá đổi sau khi đặt và trước khi vào. |
| 009 · Báo cáo | 4/4 | Cộng giao dịch hoàn tất theo ngày thu, báo chênh lệch | Local có 50.000đ thiếu chứng từ. |
| 010 · Gói dịch vụ | 4/4 | Sổ gia hạn tách riêng, điều chỉnh và kiểm tra chênh hạn | Chính sách hết hạn, đổi gói và xác nhận lặp cần chặt hơn. |
| 011 · Quản trị | 4/4 | Khóa tài khoản, phân quyền, nhật ký | Chốt thời hạn lưu và người được xem dữ liệu nhạy cảm. |
| 012 · Ngoại lệ | 4/4 | Hàng đợi sự cố, xe ở lâu, suất đã đến quá hạn | Cần quy trình đối chiếu lượt lịch sử và nhắc lại sự cố kéo dài. |

### Những quyết định nên giữ

- **Không vé gửi xe.** Khách vãng lai không có điện thoại vẫn được gửi, nhân viên đối chiếu tại bãi và thu phí ở cổng. Khách tra web cần đúng biển, số điện thoại gắn với lượt và OTP. Không kế thừa điện thoại từ lần gửi trước.
- **Mã xe cố định.** Chuẩn hóa biển thành chữ in hoa viết liền, dùng lại mã xe và tạo lượt mới mỗi lần vào. Phạm vi hiện tại gồm 2 số, 1 chữ và 5 số. Biển ngoài mẫu cần quy định riêng nếu mở rộng.
- **Giữ suất chung.** Trong 5 km và 15 phút lái xe, cộng 5 phút vào thời gian làm tròn lên, giới hạn 10–20 phút. Ví dụ 2,7 km và 12 phút cho 17 phút giữ nếu bãi đủ điều kiện. Gán ô khi vào. Xe đã trả phí vẫn chiếm suất đến khi ra.
- **Phí D01.** Giá 25.000đ/60 phút, miễn 15 phút đầu, ở 65 phút thu 25.000đ với lượt mới. Lượt dùng công thức cũ có thể khác. Tách phí xe khỏi gia hạn gói.
- **Trải nghiệm khách.** Giữ trang chủ, đăng nhập và ba dashboard quản trị, chủ bãi, nhân viên riêng. Giữ liên hệ tại địa chỉ bãi, ảnh có nhãn minh họa và giao diện tự thích ứng.

## 3. Kiểm chứng dữ liệu Local

| Bãi | Cách vận hành | Giờ | Đơn giá / 60 phút | Lượt mở | Ô đánh dấu bận độc lập |
|---|---|---|---|---:|---:|
| 1 | Đếm lượt, sức chứa 10 | 06:00–23:00 | 25.000đ | 2 | 5 ô lưới cũ, không dùng để tính |
| 2 | Sơ đồ | 24/7 | 30.000đ | 0 | 2 |
| 3 | Sơ đồ | 24/7 | 20.000đ | 0 | 10 |

Cả ba bãi đã duyệt, miễn 15 phút và cho 15 phút ra sau khi trả. Không có suất đặt, ảnh lưu, giao dịch thanh toán, chứng từ gia hạn hoặc sự cố trong các bảng tương ứng tại thời điểm đọc. Không thấy biển trùng giữa các lượt mở. Không có lượt mở quá 24 giờ.

**Tiền.** Một lượt COMPLETED ghi AmountPaid = 50.000đ. Bảng PaymentTransactions trống. Số thu có chứng từ là 0đ. Mã tạo dữ liệu mẫu có lượt ghi 50.000đ trực tiếp. Điều này phù hợp với dữ liệu mẫu, chưa đủ để kết luận thất thoát. Giữ chênh lệch trên báo cáo, phân loại “lịch sử thiếu chứng từ” và không tạo giao dịch bù. Xem [mã dữ liệu mẫu](../Data/DbInitializer.cs) và [đối soát](../Services/ReportingService.cs).

**Ô.** 17 ô OCCUPIED thiếu lượt tương ứng gồm 5 ô của bãi thường và 12 ô ở hai bãi có sơ đồ. Mã mẫu tạo ô bận và nhân viên cũng được đánh dấu tay. 12 ô này làm giảm khả năng nhận thêm nếu tiếp cận được. Chưa có căn cứ coi đó là 12 xe bị mất lượt. Cần tách số ô gán xe, ô bận độc lập, ô bảo trì và ô cô lập. Không tự động mở lại ô.

**Lượt cũ.** Một lượt EXPIRED chưa có CheckOutAt, ngoài hai lượt PARKING và một lượt COMPLETED. Công thức sức chứa chỉ đếm PARKING và PAID. Xác minh nguồn và tình trạng xe trước khi điều chỉnh. Không tự điền giờ ra. Tác vụ hiện tại chỉ gắn NeedsReview cho xe ở lâu.

## 4. Những điểm chưa hợp lý và cách nghiệm thu sau sửa

**P1** cần xử lý trước buổi demo chính. **P2** cần xử lý trước khi chốt đồ án hoặc mở rộng phạm vi. Các nhận định bên dưới dựa trên đường đi trong mã ở ef5e22f. Chưa tái hiện bằng thao tác ghi trong lần rà soát này.

### P1 · 01. Khách còn hạn giữ nhưng bãi đổi giờ

Khi đặt, máy chủ kiểm tra giờ đến hết thời gian giữ. Khi cập nhật bãi, chủ bãi có thể đổi giờ ngay. Lúc nhận xe, hệ thống lại kiểm tra giờ hiện tại trước khi đối chiếu suất. Ví dụ đặt lúc 21:45, hạn 22:02, chủ bãi đổi giờ đóng từ 23:00 thành 22:00. Khách đến lúc 22:01 vẫn còn hạn nhưng có thể bị chặn. Còn một trường hợp tương tự khi nhân viên đã bấm Đã đến trước giờ đóng và hoàn tất sau giờ đóng.

**Đề xuất.** Chặn sửa giờ gây xung đột hoặc hẹn hiệu lực sau suất cuối. Nếu phải đóng khẩn cấp, dùng quy trình tạm khóa D03. Quy định rõ quyền hoàn tất cho xe đã đến trong giờ khi bãi vẫn được duyệt. Không tự cho xe vào bãi tạm khóa.

**Đạt khi** kiểm thử được khách đến sớm, đúng hạn, quá hạn, đã đến trước lúc đóng và tạm khóa giữa chừng. Không mất suất âm thầm. [UpdateLot](../Controllers/OwnerController.cs) dòng 504–518 · [Reserve và Enter](../Services/ParkingOperations.cs) dòng 71–95 và 419–435.

### P1 · 02. Có thể lưu giờ và giá không hợp lệ

Hai biểu mẫu dùng văn bản tự do cho giờ. Máy chủ chấp nhận chuỗi giờ khi lưu, nhưng khi vận hành chỉ hiểu 24/7 hoặc khoảng giờ phân tích được. Đơn giá âm có thể bị đổi thành 0, đơn vị thời gian bằng 0 bị đổi thành 1. Khác với yêu cầu báo lỗi ngay khi nhập sai.

**Đề xuất.** Chọn 24/7 hoặc hai trường giờ. Kiểm tra cả trên màn hình và máy chủ bằng cùng quy tắc. Từ chối dữ liệu sai, giữ nội dung đã điền, chỉ cho giá 0 khi chủ bãi xác nhận miễn phí. Không thay âm thầm bằng giá khác.

**Đạt khi** thử giờ sai, giờ mở trùng giờ đóng, ca qua đêm 22:00–06:00, giá âm, đơn vị 0, trường trống. Chỉ dữ liệu hợp lệ được ghi. [Biểu mẫu](../Views/Owner/Infrastructure.cshtml) dòng 255–268, 317–319 · [CreateLot và UpdateLot](../Controllers/OwnerController.cs) dòng 467–518 · [Availability.Open](../Services/Availability.cs) dòng 59.

### P1 · 03. Cùng một bãi có thể hiện khác nhau giữa các trang

Trang chủ kiểm tra giờ mở, còn trang bản đồ và trang giá hiển thị nhãn sức chứa chủ yếu theo số ô trống. Bãi 1 sau 23 giờ có thể còn chỗ về mặt vật lý nhưng không nhận khách. Danh sách gần nhất trên bản đồ dùng khoảng cách đường thẳng, trang chủ dùng tuyến lái xe. Khi mở trang lâu, yêu cầu cập nhật 30 giây chỉ làm mới một phần dữ liệu của các bãi đã có. Giá, cổng, bãi mới và phần liên hệ có thể cũ.

**Đề xuất.** Dùng chung một kết quả trạng thái công khai trên ba trang. Hiển thị Đóng cửa, Đang xác minh, Hết chỗ và Còn nhận xe trước khi đề nghị đặt. Ghi rõ “đường thẳng” cạnh khoảng cách ước tính, kèm đơn vị thời gian của giá. Làm mới danh sách khi đổi trạng thái và yêu cầu xác nhận nếu biểu giá đã thay đổi. Giữ quy tắc D01 chốt giá lúc vào, nói rõ ngay khi khách đặt.

**Đạt khi** thay đổi giờ, đơn giá và trạng thái duyệt ở một cửa sổ, cửa sổ khách phản ánh đúng sau một chu kỳ. Không dùng đường thẳng để cho phép giữ. [HomeController](../Controllers/HomeController.cs) · [Map](../Views/Home/Map.cshtml) dòng 155–177, 200–213 · [Pricing](../Views/Home/Pricing.cshtml) · [parking.js](../wwwroot/js/parking.js) dòng 119–130.

### P1 · 04. Số liệu mẫu khó giải thích khi đối soát

Báo cáo tiền có cơ chế báo chênh. Dữ liệu mẫu hiện chưa đủ để diễn tập cả giao dịch khớp, giao dịch thiếu và ô bận có lý do trong một quy trình rõ ràng.

**Đề xuất.** Chuẩn bị hai bộ dữ liệu thử tách biệt. Bộ thông thường có lượt, giao dịch và ô khớp. Bộ ngoại lệ chủ động tạo khoản 50.000đ thiếu chứng từ, ô bận độc lập và lượt hết hạn cần kiểm tra. Gắn nhãn tình huống. Giữ nguyên Local đến khi có đối chiếu.

**Đạt khi** người trình bày giải thích được số xe, số suất, số ô và từng khoản tiền, có thể chạy lại không nhân đôi dữ liệu. [Availability](../Services/Availability.cs) dòng 11–31 · [StaffController](../Controllers/StaffController.cs) dòng 265–299 · [ReportingService](../Services/ReportingService.cs) dòng 181–209.

### P2 · 05. Gia hạn gói và thay đổi hạn mức

Màn hình gửi giá kỳ vọng và mã yêu cầu, nhưng phía máy chủ cho phép bỏ trống. Mã trống được tạo mới, giá chỉ được so khi có giá kỳ vọng. Khi gửi lại cùng mã, hệ thống kiểm tra chủ và bãi trước khi trả kết quả cũ, chưa so đủ gói và số kỳ. Đổi gói có hiệu lực ngay trong khi thời hạn còn lại được cộng tiếp.

**Đề xuất.** Bắt buộc mã yêu cầu, giá kỳ vọng và kỳ hợp lệ. Cùng mã chỉ khôi phục khi nội dung giống nhau. Tách gia hạn cùng gói với đổi gói. Gói thấp hơn áp dụng kỳ sau nếu vượt hạn mức. Quá hạn chỉ cảnh báo và chặn thêm tài nguyên theo chính sách được duyệt, luôn cho xử lý xe đang gửi.

**Đạt khi** thử gửi lặp, thay giá, đổi kỳ, hạ gói dưới số nhân viên đang có và hết hạn giữa ca. [RenewPlan](../Controllers/OwnerController.cs) dòng 398 · [RenewServicePlan](../Services/ParkingOperations.cs) dòng 518–562.

### P2 · 06. Cảnh báo xe ở lâu và thao tác chỉnh ô

Tác vụ xe ở lâu chỉ quét lượt chưa gắn NeedsReview. Nhánh kết luận xe vẫn đỗ ghi chú và đóng sự cố. Chưa thấy lịch kiểm tra lại khi xe tiếp tục ở lâu. Đánh dấu ô bận thủ công chưa thể hiện nguyên nhân riêng trong thao tác đó.

**Đề xuất.** Lưu lần kiểm tra gần nhất, hẹn lần kế tiếp và hiển thị danh sách ô bận chưa gắn lượt. Khi đổi trạng thái thủ công cần lý do. Không tự trả ô hoặc đóng lượt. [Tác vụ định kỳ](../Services/StaleSessionCleanupService.cs) dòng 44–61 · [Xử lý sự cố](../Services/ParkingOperations.cs) dòng 397–416.

### P2 · 07. Mở rộng từ ba bãi lên nhiều bãi

Trình duyệt đang gọi tính tuyến lần lượt cho từng bãi và vẽ lại kết quả sau từng phản hồi. Ghi nghiệp vụ dùng khóa SQL chung để tránh tranh suất. Cách này đơn giản ở quy mô demo, nhưng một bãi chậm có thể làm bãi khác phải đợi.

**Đề xuất.** Đo độ trễ với 3, 20 và 50 bãi thử. Ưu tiên tính tuyến cho nhóm gần trước, bảo đảm khách vẫn có thể tìm bãi khác. Chỉ thay khóa khi có số đo, sau khi chạy lại tranh suất cuối, trùng biển và trùng số điện thoại liên bãi. [Tính tuyến](../wwwroot/js/parking.js) dòng 156–177 · [Giao dịch](../Services/ParkingOperations.cs) dòng 14–28.

## 5. Quyền riêng tư và giới hạn vận hành

- **OTP.** Mã mô phỏng hiển thị ở Development, chưa chứng minh người dùng sở hữu số điện thoại. Ngoài Development chưa có dịch vụ SMS. Không dùng số thật để demo. Trước khi triển khai cần kênh xác minh thực, quản lý khóa riêng và kiểm tra thu hồi quyền. [GuestAccess](../Services/GuestAccess.cs) · [Program](../Program.cs).
- **Phiên tra cứu.** OTP và quyền xem ở bộ nhớ một tiến trình. Khởi động lại có thể làm mất quyền tạm thời. Cần hướng dẫn lấy lại bằng OTP mới. Với bản demo một máy, chưa cần thêm hệ thống lưu phiên phân tán.
- **Ảnh và vị trí.** Duy trì mặc định không lưu ảnh, chỉ lưu theo đồng ý đến lúc xe ra. Chốt thời hạn xử lý nếu lượt bị bỏ quên. Khi sử dụng GPS, thông báo tọa độ được gửi đến dịch vụ tính tuyến bên ngoài. Dùng địa chỉ cổng để liên hệ, không đưa số cá nhân lên trang khách.
- **Phạm vi an toàn.** Đã có phân quyền và thu hồi phiên, vẫn cần rà soát độc lập trước khi triển khai công khai. Đặc biệt kiểm tra giới hạn đăng nhập, phạm vi từng thiết bị, nhật ký và tách rõ môi trường mô phỏng. Báo cáo này không chứng nhận an toàn hệ thống.

## 6. Phần cần thêm, giữ đơn giản hoặc lược bỏ

| Quyết định | Đề xuất cho phạm vi đồ án |
|---|---|
| Thêm ngay | Trạng thái công khai thống nhất, báo xung đột giờ, giá dự kiến khi đặt, danh sách chênh lệch theo bãi có lý do. |
| Thêm nếu còn thời gian | Màn hình diễn tập cho dữ liệu giả, lịch nhắc kiểm tra xe, ảnh riêng từng bãi khi có ảnh được phép dùng. |
| Giữ đơn giản | 2D mặc định, 3D tùy chọn. Màn hình giá riêng giữ thông tin chi tiết, trang chủ chỉ cần bảng so sánh ngắn. |
| Lược khỏi luồng chính | Thuật ngữ CAD, tên bãi dài có chữ Demo CAD, thông số kỹ thuật thiết bị và gói dịch vụ trên giao diện khách. Dùng nhãn “Sơ đồ bãi” và “Vị trí mẫu”. |
| Chưa triển khai | Tài khoản bắt buộc cho khách, vé gửi xe, chọn ô từ xa, ví điện tử, SMS thật, nhận diện xe máy, điều khiển phần cứng, thêm vai trò quản lý trung gian. |
| Không xóa vội | Dữ liệu lưới bãi thường, trường Ticket cũ, lượt EXPIRED, ô bận độc lập và chứng từ lịch sử. Kiểm tra phụ thuộc, sao lưu và diễn tập chuyển đổi trước khi dọn. |

## 7. Kế hoạch hoàn thiện và điều kiện nghiệm thu

Các mã dưới đây là đề xuất mới, chưa tính vào mẫu số 59 công việc đã có.

| Đợt | Việc cần làm | Bằng chứng kết thúc |
|---|---|---|
| A · Trước demo | A1 kiểm tra giờ, giá. A2 bảo vệ suất cũ. A3 đồng bộ bản đồ, giá và trang chủ. A4 chuẩn hóa dữ liệu thử và đối soát. | Có kiểm thử tái hiện từng trường hợp P1 trước và sau sửa. Không tự thay đổi lịch sử. |
| B · Kiểm chứng | B1 đo cổng và tuyến. B2 đo OCR. B3 diễn tập bàn giao ca, mất mạng và luồng bãi sơ đồ. | Đóng 4 task thực địa, đánh giá lại từng ca đang một phần. |
| C · Chốt đồ án | C1 chốt chính sách gói, ca và lưu dữ liệu. C2 kiểm thử lại 53 ca trên cùng phiên bản. C3 thử phục hồi trên database riêng và rà soát tài liệu. | Có biên bản cùng mã Git, kết quả từng ca, danh sách giới hạn và hướng dẫn phục hồi. |

### Sáu ca chưa thể đánh dấu đạt toàn bộ

| Mã | Bằng chứng còn thiếu |
|---|---|
| TC-002-5 | Xe xa 10 km, kéo điểm tìm kiếm gần bãi, kiểm tra thêm trường hợp sắp đóng bằng tuyến thực. |
| TC-005-3 | Xe vào 21:59 còn hiển thị sau 22:00 ở dashboard ca kế, giữ đúng một lượt. |
| TC-006-1 | Đọc ảnh thật và webcam có đáp án, giữ ảnh khi ghi nhận đến và yêu cầu lý do sửa. |
| TC-006-2 | Tập ảnh âm, từ chối camera và ảnh khó đọc không sinh biển giả hoặc lượt xe. |
| E01 | Trên cùng một lượt, giữ suất → OCR → vào → đổi ô → xem đường → thanh toán → ra. Kiểm tra sức chứa về đúng ban đầu. |
| E05 | Trên cùng một phiên, mất phản hồi sau ghi, xác minh lấy lại suất, đổi quyền và thử thao tác từ trang cũ. |

**Bốn task thực địa** là 001-T003, 002-T002, 002-T010 và 006-T002. Dùng chung một đợt khảo sát cho hai task GPS và một đợt đo cho hai task OCR. Chuẩn bị ít nhất 30 mẫu có biển và 10 mẫu không có biển được phép dùng, tách ảnh một dòng, hai dòng, mờ, thiếu sáng và webcam. Ghi tỷ lệ đúng toàn biển, sai, bỏ sót, nhận nhầm và thời gian. Chốt ngưỡng trước khi đo. Lần mở webcam 1280 × 720 trước đây chỉ chứng minh thiết bị và phần mềm hoạt động.

**Việc chung chưa kết thúc.** UI03 còn zoom thật 200%, QR dài và minh họa đã ẩn thông tin. QA02–04 cần chạy lại đồng bộ và hoàn tất hồ sơ bàn giao. Không cộng các mục này với 6 ca một phần để tính phần trăm mới vì có trùng phạm vi.

## 8. Hồ sơ đối chiếu

[Danh mục tính năng](README.md) · [Quyết định D01–D05](decisions.md) · [Bảng nghiệm thu](acceptance-register.md) · [Bản kiểm tra trước](release-check.md) · [Kế hoạch](completion-plan.md) · [Biên bản thực địa](field-check.md) · [Mô hình dữ liệu](database.md) · [Kiểm thử trang khách](../tests/Acceptance/home.cjs)

**Khuyến nghị cuối cùng.** Bắt đầu từ A1 và A2. Một suất đã xác nhận cần có cách xử lý rõ ràng ngay cả khi bãi thay đổi giờ hoạt động. Đây là điều khách và nhân viên đều có thể kiểm chứng trực tiếp trong buổi bảo vệ.