# SmartParking · Kế hoạch bàn giao và mở rộng

[Trang dự án](README.md) · [Chi tiết Sprint 1–6](MoTaCongViec.md) · [Hồ sơ 12 tính năng](specs/README.md) · [Bảng nghiệm thu](specs/acceptance-register.md)

**Phụ trách** · Hồ Sỹ Đông. Kế hoạch cập nhật ngày 17/12/2026. Tuần 1–6 là hồ sơ bổ sung theo kế hoạch. Tuần 7–9 là lịch đề xuất. Ước lượng dưới đây tính theo giờ công cho một người, chưa phải thời gian thực tế.

Mã được công bố tập trung tại [04a6374](https://github.com/hodong440-droid/smart-parking-management/commit/04a6374279e7f00f10fc3ed4d76c56c721625f0f) và bộ kiểm thử tại [9ba1ee3](https://github.com/hodong440-droid/smart-parking-management/commit/9ba1ee34694d59c4e1615dbb39a1af587e3bda0a). Xem [liên kết từng Task với mã và hồ sơ](MoTaCongViec.md).

## 1. Kế hoạch tối ưu sau rà soát bản 0fcc8b3

**Bước tiếp theo** · Sprint 7 đã hoàn thành trong phạm vi demo. Đã hoàn thành [B01](specs/010-service-plans/tasks.md#b01), [B02](specs/009-reporting/tasks.md#b02), [B03](specs/010-service-plans/tasks.md#b03) và [C01](specs/009-reporting/performance.md). Đã thiết lập [C02](specs/testing.md#c02). Tiếp theo là nghiệm thu tại [#9](https://github.com/hodong440-droid/smart-parking-management/issues/9). Xem [ba đợt mở rộng đã duyệt](#mo-rong). Giữ ASP.NET Core MVC, SQL Server và quy trình gửi xe không vé. Ưu tiên đúng lượt, đúng bãi và đúng số tiền. Các ô chưa đánh dấu là việc dự kiến.

| Mốc đề xuất | Phạm vi | Giờ công | Điều kiện chuyển bước |
|---|---|---:|---|
| 16–20/12 · Sprint 7 | A01–A03 và [#8](https://github.com/hodong440-droid/smart-parking-management/issues/8) | 16–25 | Ba lỗi có kiểm thử hồi quy. Tìm bãi vẫn hoạt động khi mất kết nối ngoài. |
| 21–27/12 · Sprint 8 | B01–B03, C01–C02 và [#9](https://github.com/hodong440-droid/smart-parking-management/issues/9) | 26–39 | Đối soát đúng, có số đo hiệu năng và kết quả nghiệm thu cùng phiên bản. |
| 28/12–03/01 · Sprint 9 | [#10](https://github.com/hodong440-droid/smart-parking-management/issues/10) | 10–14 | Cài lại được, khôi phục được và diễn tập đủ ba tình huống. |

**Khối lượng dự kiến cho một người** · Sau C02, còn 22–32 giờ cho Sprint 8 và 9 theo ước lượng ban đầu. Ba đợt mở rộng thêm 34–54 giờ, tổng cộng 56–86 giờ nếu làm đủ cả hai phần. Các số này chưa tính khảo sát #11, R01–R02 và các tính năng chờ điều kiện. Không cộng lại Sprint 7 đã hoàn thành. Lịch triển khai mở rộng chưa chốt ngày.

### Sprint 7 · Sửa lỗi trước khi tối ưu

Đã tách A01–A03 thành [#12](https://github.com/hodong440-droid/smart-parking-management/issues/12), [#13](https://github.com/hodong440-droid/smart-parking-management/issues/13) và [#14](https://github.com/hodong440-droid/smart-parking-management/issues/14). Xem [kết quả và giới hạn thử nghiệm](specs/phase-b.md#sprint-7). Ước lượng 10–15 giờ bao gồm viết ca tái hiện trước khi sửa. Chạy #8 thêm 6–10 giờ theo mục 2. Dấu hoàn thành A01–A03 tính cho bản sửa và kiểm thử mô phỏng. Các ca bổ sung theo môi trường thuộc #9.

- [x] **A01 · 5–7 giờ · Cổng và sự cố**. Bãi 24/7 đã nhận xe quá hạn đối chiếu 8 phút, chuyển suất sang USED và để sự cố IN_PROGRESS. Theo [D04](specs/decisions.md), giữ suất ARRIVED trong sức chứa nhưng chặn nhận thông thường khi đến hạn hoặc đang chờ đối chiếu. Sửa [CanAdmit](Services/Availability.cs) và [Enter, ResolveHold, ResolveIncident](Services/ParkingOperations.cs). Ghi quyết định, người xử lý, lý do, lượt, ô và trạng thái sự cố trong cùng giao dịch. Khi đã chuyển cấp, chủ bãi đối chiếu theo [ma trận quyền](specs/permissions.md). Không tự cho xe vào hoặc nhả chỗ khi chưa rõ kết quả.
  - **Đạt khi** thử cả giao diện và API ở trước hạn 1 giây, đúng hạn, sau hạn, bãi mở 24/7, đóng rồi mở lại và tạm khóa. Khi chờ, không tạo lượt, vẫn giữ đúng một suất. Sau quyết định hợp lệ, chỉ tạo một lượt hoặc trả một suất, kể cả khi gửi lặp hoặc xử lý đồng thời. Không còn sự cố treo sau khi hoàn tất. Kiểm tra sai bãi và tài khoản đã khóa.
- [x] **A02 · 3–5 giờ · Gia hạn đúng bãi**. Khi lọc bãi 2, cả ba nút so sánh gói vẫn trỏ bãi 1. Bỏ phụ thuộc vào phần tử đầu trong [Billing](Views/Owner/Billing.cshtml). Tách bộ chọn bãi gia hạn khỏi bộ lọc sổ thu. Hiện tên, địa chỉ, gói cũ và mới, số kỳ, hạn mới, số tiền. Kiểm tra quyền theo bãi tại máy chủ.
  - **Đạt khi** đổi thứ tự danh sách, chọn B, mở lại hộp thoại rồi xác nhận. Chỉ B thay đổi và có đúng một chứng từ. A giữ nguyên. Thử một bãi, nhiều bãi, chưa chọn và đổi bãi khi đang xem báo giá.
- [x] **A03 · 2–3 giờ · Trạng thái gói**. Gói còn 12 giờ đang báo hết hạn. So sánh thời điểm trực tiếp, dùng chung nguồn giờ và hàm hiển thị cho chủ bãi và quản trị. Dưới một ngày hiển thị giờ và phút.
  - **Đạt khi** hai vai trò khớp tại các mốc còn 24 giờ, 12 giờ, 1 phút, đúng hạn và sau hạn. Kiểm tra giờ Việt Nam trên máy cấu hình UTC và UTC+7. Hết hạn gói không chặn xe ra.

### Sprint 8 · Gói dịch vụ, giao diện và báo cáo

Sau A02–A03. Tổng 8–12 giờ. Đối chiếu [009](specs/009-reporting/spec.md) và [010](specs/010-service-plans/spec.md).

- [x] **B01 · 4–6 giờ** · [#18](https://github.com/hodong440-droid/smart-parking-management/issues/18) · [Kết quả](specs/010-service-plans/tasks.md#b01). Thống nhất kỳ theo tháng lịch hoặc số ngày cố định trên màn hình, báo giá và chứng từ. Giữ tương thích quy tắc hiện tại cho gói 30 ngày tính theo tháng lịch. Máy chủ xác nhận lại gói, bãi, kỳ, giá và hạn trước khi ghi. Bắt buộc mã yêu cầu, gửi lặp cùng nội dung trả chứng từ cũ, đổi nội dung cùng mã phải bị từ chối. Thử gói 7, 30, 90 ngày, cuối tháng, năm nhuận, đổi giá, đổi độ dài kỳ và ẩn gói giữa chừng.
- [x] **B02 · 3–4 giờ** · [#19](https://github.com/hodong440-droid/smart-parking-management/issues/19) · [Kết quả](specs/009-reporting/tasks.md#b02). Tách rõ gia hạn, lịch sử xe và đối soát trong [Billing](Views/Owner/Billing.cshtml). Giữ bộ lọc theo bãi, biển, ngày và trang. Phân biệt ngày vào với ngày thanh toán, tách hai sổ thu. Phân trang lịch sử và gia hạn, ghi số dòng trên tổng. Thử 41 lượt, 51 gia hạn, xe qua nửa đêm và nhân viên có hơn 100 lượt. Tổng toàn kỳ không thay đổi khi chuyển trang.
- [x] **B03 · 1–2 giờ**. Việt hóa trạng thái, thêm nhãn nhập, hiện rõ bãi đang thao tác. Ẩn hoặc ghi “Dự kiến” với xuất Excel/PDF, giới hạn số bãi và ô chưa thực thi đầy đủ. Khi hạ gói, giữ dữ liệu hiện có và cảnh báo vượt hạn mức.

### Sprint 8 · Hiệu năng và kiểm thử tự động

Tổng 6–9 giờ để đo, sửa điểm tốn kém nhất và tạo kiểm tra tự động tối thiểu. Chạy trước vòng nghiệm thu #9. Nếu cần thay đổi sâu, lập việc riêng sau khi có số liệu.

- [x] **C01 · 4–6 giờ**. Dùng dữ liệu giả 3, 30, 100 bãi, cùng kịch bản và phần cứng trước/sau. Đo số truy vấn, số dòng, bộ nhớ, trung vị, p95 và thời gian chờ khóa ở trang chủ, dashboard, giữ suất và nhận xe. Ưu tiên tổng hợp ở SQL tại [OwnerController](Controllers/OwnerController.cs), chỉ tải 7 ngày cho biểu đồ. Kiểm tra chi phí tải sơ đồ mỗi 30 giây, truy vấn ô cùng thiết bị và đối soát toàn lịch sử. Công bố bảng đo và chọn thay đổi có hiệu quả, số chỗ và sổ thu phải khớp trước/sau. Chưa chia khóa ghi toàn hệ thống nếu chưa chứng minh nút thắt và bảo toàn tranh suất liên bãi.
- [x] **C02 · 2–3 giờ**. Cố định phiên bản công cụ kiểm thử, thêm lệnh chạy nhanh và GitHub Actions cho build Release, Rules, kiểm tra cú pháp JS và bộ đánh giá ngoại tuyến trên mỗi PR. Kiểm tra xử lý lỗi bằng một ca thất bại có chủ ý trên nhánh thử. Bộ SQL và Edge chạy tách biệt theo #9, không dùng cấu hình cá nhân.

<a id="mo-rong"></a>

### Ba đợt mở rộng đã duyệt

Bắt đầu sau khi #9 có bản ứng viên ổn định. Ưu tiên M1.1 và M1.2 để có thể trình diễn ngay tình huống hết suất. Giữ lịch đóng gói #10. Nếu một phần chưa qua kiểm thử khi chốt bản demo, giữ bản ổn định và chuyển phần đó sang lần phát hành tiếp theo. Mỗi phần đưa vào bản bàn giao đều cần chạy lại các ca bị ảnh hưởng và cập nhật tài liệu trước khi tạo tag.

| Đợt | Công việc và phụ thuộc | Giờ công dự kiến | Kết quả có thể trình diễn |
|---|---|---:|---|
| [#15](https://github.com/hodong440-droid/smart-parking-management/issues/15) · M1 | Sau #9, dùng quy tắc phí và sức chứa hiện có | 10–16 | Hai khách tranh suất cuối, khách còn lại chọn bãi khác. Nhân viên đối chiếu được lượt. |
| [#16](https://github.com/hodong440-droid/smart-parking-management/issues/16) · M2 | Sau M1, dùng các mốc sự kiện và số đo C01 | 14–22 | Hai bãi cập nhật độc lập. Chủ bãi xem được giờ cao điểm và cảnh báo đúng phạm vi. |
| [#17](https://github.com/hodong440-droid/smart-parking-management/issues/17) · M3 | Sau M2, dùng SQL thử và quy trình khôi phục của #9 | 10–16 | Diễn tập đồng bộ trên màn hình khách, nhân viên và quản trị. |

**M1 · Chọn bãi và đối chiếu lượt** · Đặc tả [001](specs/001-lot-availability/spec.md), [002](specs/002-nearby-reservation/spec.md), [008](specs/008-fees-payments/spec.md) và [011](specs/011-admin-audit/spec.md).

- [ ] **M1.1 · 4–6 giờ** · Nhập số phút dự kiến gửi một lần, so sánh số chỗ, thời gian lái xe và phí tại từng bãi. Dùng PricingService cho cả báo giá và thu phí. Gắn nhãn gần nhất theo tuyến, rẻ nhất theo tổng phí. Gợi ý cân bằng bằng cách chọn bãi rẻ nhất trong nhóm đến chậm hơn bãi nhanh nhất tối đa 5 phút, nếu bằng giá ưu tiên đến sớm. Đây là ngưỡng đề xuất có thể điều chỉnh. Bãi thiếu tuyến vẫn hiện giá, không gợi ý giữ. Thử đúng phút miễn phí, vượt một phút, trần ngày và đổi giá.
- [ ] **M1.2 · 3–5 giờ** · Khi xác nhận thất bại vì hết chỗ hoặc bãi tạm khóa, cập nhật sức chứa, giữ bộ lọc và gợi ý tối đa ba bãi đủ điều kiện. Chỉ tạo yêu cầu mới khi khách chọn lại, kiểm tra lại tuyến, giờ mở, sức chứa và OTP đúng bãi. Nếu mất phản hồi, tra lại kết quả cũ trước. Thử hai khách đồng thời và gửi lặp, kiểm tra mỗi xe chỉ có một suất còn hiệu lực.
- [ ] **M1.3 · 3–5 giờ** · Hiển thị các mốc đặt, đến, nhận xe, gán hoặc đổi ô, thu tiền và ra theo mã xe cố định và từng lượt. Dùng dữ liệu đã có, không tự điền sự kiện thiếu. Nhân viên xem lượt phục vụ tại bãi được giao, chủ xem bãi mình. Khách tra từng lượt theo D05, không công khai lịch sử theo biển. Thử xe không có điện thoại và xe từng gửi ở hai bãi khác chủ.

**M2 · Điều hành nhiều bãi** · Đặc tả [003](specs/003-access-control/spec.md), [009](specs/009-reporting/spec.md) và [012](specs/012-exceptions/spec.md).

- [ ] **M2.1 · 6–9 giờ** · Bản đồ và bảng số liệu nhận thông báo SignalR sau khi giao dịch thành công. Tải lại dữ liệu từ API đã phân quyền. Tách số liệu công khai khỏi sự kiện nội bộ, kiểm tra lại quyền khi kết nối lại hoặc chuyển bãi. Khi mất kết nối, hiện thời điểm đồng bộ và dùng cơ chế làm mới định kỳ. Thử vào, ra, hủy, đổi ô, khóa bãi và nhận sự kiện lặp. Số liệu cuối phải khớp SQL.
- [ ] **M2.2 · 4–6 giờ** · Trung tâm thông báo cho bãi sắp đầy, đầy, suất quá hạn và lệch sức chứa. Đề xuất cảnh báo khi còn trên 0 và tối đa 10% tổng sức chứa sử dụng được. Gộp theo bãi và loại cảnh báo, cho đánh dấu đã đọc riêng từng người. Chỉ đóng sự cố qua quy trình nghiệp vụ. Thử mất mạng, kết nối lại và bãi hết cảnh báo.
- [ ] **M2.3 · 4–7 giờ** · Thống kê giờ cao điểm theo múi giờ Việt Nam. Tính tỷ lệ lấp đầy bằng tổng phút xe chiếm chỗ chia tổng phút chỗ có thể phục vụ trong kỳ. Tách suất giữ khỏi xe đang đỗ. Xe đã thanh toán chưa ra vẫn chiếm chỗ. Khi thiếu lịch sử sức chứa hoặc mẫu số bằng 0, báo thiếu dữ liệu. Thử lượt qua đêm và ô bảo trì giữa giờ.

**M3 · Mô phỏng và diễn tập** · Dùng [luồng nghiệp vụ](specs/workflows.md) và [quy trình kiểm thử](specs/testing.md).

- [ ] **M3.1 · 4–6 giờ** · Tạo bảng điều khiển chỉ dành cho môi trường demo và database mẫu riêng. Cho chạy, tạm dừng, đổi tốc độ phát sự kiện ×1, ×5, ×10. Phân biệt tốc độ phát với đồng hồ tính phí. Gọi dịch vụ nghiệp vụ như giao diện thật, không sửa trực tiếp số chỗ.
- [ ] **M3.2 · 4–6 giờ** · Kịch bản có thể lặp lại cho bãi thường và bãi có sơ đồ, gồm cao điểm, bãi đầy, OCR cần xác minh, tạm khóa khi có khách và khôi phục kết nối. Đối chiếu suất, lượt, ô và tiền ở ba màn hình. Gắn nhãn mô phỏng, không dùng kết quả làm độ chính xác thực địa.
- [ ] **M3.3 · 2–4 giờ** · Khôi phục theo mã lần chạy trong database thử. Kiểm tra từ chối trên cấu hình vận hành, chạy lại hai lần cùng dữ liệu đầu vào và so số dư cuối. Ghi video cùng biên bản diễn tập.

**Cách triển khai** · Trước mỗi đợt, cập nhật spec, plan và tasks của tính năng liên quan. Kiểm tra dữ liệu hiện có trước khi đề xuất migration. Nếu cần thêm bảng, chỉ thử trên SQL tách biệt, có phương án khôi phục. Khi đóng Issue, gắn commit, kết quả đã đo và giới hạn còn lại. Báo cáo trước 14 giờ thứ Bảy theo phần thực sự hoàn thành.

### Phần chờ điều kiện

- [ ] **Dự báo còn chỗ khi đến** · Sau M2.3 và khi có đủ lịch sử đã kiểm chứng. So với cách lấy số chỗ hiện tại trên tập kiểm tra theo thời gian. Kết quả chỉ để tham khảo, không dùng cấp suất. Chưa lập lịch huấn luyện mô hình.
- [ ] **Giao diện sáng và tối** · Sau B03, chuẩn hóa màu dùng chung, kiểm tra độ tương phản, biểu đồ, bản đồ và tiêu điểm bàn phím ở cả hai chế độ.
- [ ] **PWA** · Sau khi ổn định luồng mất mạng. Thử cài trên điện thoại, chỉ lưu tài nguyên công khai tĩnh. Không lưu OTP, dữ liệu lượt, giao dịch hoặc dùng sức chứa cũ để nhận đặt chỗ ngoại tuyến.
- Tiếp tục hoãn ứng dụng di động riêng, chatbot, nhận diện khuôn mặt, barie và cảm biến thật. SMS, thanh toán thật và camera liên tục thuộc R02.

### Sau bản demo · Cải tiến có điều kiện

- [ ] **R01 · Tách mã theo phạm vi thay đổi**. Khi các ca hồi quy đã ổn định, tách JavaScript vẽ 2D, 3D và tìm đường khỏi [IndoorMap](Views/Home/IndoorMap.cshtml). Tách gia hạn và sự cố khỏi ParkingOperations, chia OwnerController theo nghiệp vụ, thay ViewBag ở màn hình hay thay đổi bằng ViewModel. Mỗi lần chỉ tách một phần và so kết quả trước/sau. Giữ ranh giới giao dịch chung. Duy trì một ứng dụng ASP.NET Core MVC tổ chức theo mô-đun. Controller nhận yêu cầu, dịch vụ xử lý nghiệp vụ. Chuẩn hóa lỗi API theo mã và thông báo. Rà soát chỉ mục theo số đo C01, thống nhất lưu thời điểm mới theo UTC và hiển thị giờ Việt Nam, kiểm tra dữ liệu giờ địa phương cũ trước chuyển đổi.
- [ ] **R02 · Trước vận hành thật**. Chốt thời hạn giữ ảnh khi lượt treo và nhật ký. Thử khởi động lại, nhiều máy chủ, lỗi dịch vụ và khôi phục sao lưu. Đánh giá lưu trạng thái OTP dùng chung nếu triển khai nhiều máy. Tách cấu hình Demo và Production, theo dõi tác vụ nền, thời gian phản hồi, lỗi theo mã yêu cầu và rà soát quyền. Không ghi OTP, số điện thoại, biển số hay tọa độ cá nhân vào log chẩn đoán. Chỉ lập lịch tích hợp SMS, thanh toán thật hoặc camera liên tục sau khi chốt phạm vi.

## 2. Lịch thực hiện và tiêu chí đóng việc

Mỗi thứ Bảy trước 14 giờ, tổng hợp phần đã làm, việc tiếp theo và khó khăn. Liên kết Issue với commit, kết quả kiểm tra hoặc biên bản. Dấu tích chỉ áp dụng cho từng đầu việc được mô tả. Cập nhật theo Issue khi có kết quả mới.

### [#7 · Sprint 7 (14/12 - 20/12): Công bố và kiểm tra mã nguồn SmartParking](https://github.com/hodong440-droid/smart-parking-management/issues/7)

**Ước lượng** · 3–5 giờ. **Phụ thuộc** · Bản nguồn đã rà soát và được phép công bố.

- [x] **7.1** · Đưa ứng dụng MVC, migration và giao diện vào main, ghi rõ nguồn mã nền.
- [x] **7.2** · Gắn tài liệu và kịch bản kiểm tra với từng chức năng.
- [x] **7.3** · Build Release, chạy Rules và kiểm tra bộ đánh giá trên bản công bố.

**Đầu ra** · Kho công khai có mã, hướng dẫn chạy, kiểm thử và liên kết tới các Sprint 1–6. Không cần nhận bản sao dữ liệu cá nhân.

Dùng .NET 10, SQL Server và biến môi trường. So sánh cây mã trên main với bản đã kiểm tra. Không công bố tệp cấu hình riêng, bản sao SQL hay ảnh xe thật.

### [#8 · Sprint 7 (14/12 - 20/12): Kiểm tra định tuyến và giao diện khi mất kết nối](https://github.com/hodong440-droid/smart-parking-management/issues/8)

**Ước lượng** · 6–10 giờ. **Phụ thuộc** · Bản chạy được từ #7.

- [x] **7.4** · Tái hiện và phân loại lỗi hai truy vấn OSRM gần và xa bằng tọa độ mẫu.
- [x] **7.5** · Kiểm tra tuyến hợp lệ, vượt giới hạn, mất GPS, mất nền và sát giờ đóng.
- [x] **7.6** · Kiểm tra giao diện điện thoại, máy tính và các thao tác bàn phím, ghi lại lỗi và kết quả thử lại.

[Bằng chứng kiểm tra #8](specs/phase-b.md#routing) · Đã thử trên Edge với dữ liệu mẫu. Chưa nghe kiểm chứng bằng trình đọc màn hình thực, chưa xác minh cổng ngoài đường.

**Ưu tiên cho #8** · Tách lỗi GPS, nền bản đồ và định tuyến. Lọc bãi gần trước, hủy phản hồi cũ và giới hạn số yêu cầu cùng lúc theo khả năng dịch vụ. Đo thời gian đến kết quả đầu và cuối. Kiểm tra đúng ngưỡng 5.000 m, 900 giây và vượt từng ngưỡng. Tuyến 12 phút đủ điều kiện phải cho giữ 17 phút. Thu gọn banner, đưa tìm kiếm lên trước và đo số thao tác đến nút giữ suất trên 360 × 800 và 390 × 844. Thử Tab, Escape, phóng to 200%, độ tương phản và thông báo cập nhật bằng trình đọc màn hình.

**Đầu ra** · Danh sách vẫn sử dụng được. Tuyến hợp lệ hiển thị thời gian giữ. Khi thiếu tuyến, khách nhận hướng dẫn và không thể giữ theo thời gian tự suy đoán.

Đối chiếu BookingController, parking.js và route-probe.cjs. Dùng phản hồi giả lập cho các ca xác định và tách kết quả truy vấn mạng. Đính kèm thông số màn hình và kết quả TC-002-5, giữ riêng điều kiện thực địa.

### [#9 · Sprint 8 (21/12 - 27/12): Nghiệm thu liên chức năng và đối soát](https://github.com/hodong440-droid/smart-parking-management/issues/9)

**Ước lượng** · 12–18 giờ. **Phụ thuộc** · Bản ứng viên sau #8, dùng SQL thử riêng.

- [ ] **8.1** · Dựng SQL thử sạch và thử nâng cấp từ bản cũ, kiểm tra phương án khôi phục.
- [ ] **8.2** · Chạy lại 48 ca tính năng và 5 luồng xuyên suốt trên cùng bản ứng viên.
- [ ] **8.3** · Sửa lỗi, chạy lại ca liên quan, ghi bằng chứng và điều kiện chưa đạt.

**Bổ sung cho #9** · Chạy A01–A03 và các ca B01–B03 ngoài mẫu số 53 ca cũ. Mỗi kết quả ghi mã commit, dữ liệu, bước thử, mong đợi, quan sát, bằng chứng đã ẩn thông tin cá nhân và trạng thái. Kiểm tra lỗi ở bản gốc rồi chạy lại sau sửa. Với thay đổi SQL, thử trên database tách biệt, so số suất, lượt, ô, số tiền và hạn gói trước/sau. Nếu sai, dừng phát hành và phục hồi sang database thử khác. Không thay đổi database làm việc khi kiểm thử.

**Đầu ra** · Một lượt đi qua cổng, thanh toán, bàn giao và xe ra để lại đúng một lịch sử. Số chỗ và sổ thu khớp nhau.

Dùng bộ kiểm thử Rules, PhaseOne, PhaseTwoThree, PhaseFour và Acceptance. Ghi mã commit, dữ liệu thử, kết quả trước và sau trong specs/acceptance-register.md. Chặn bàn giao khi sai quyền, sai phí, mất lượt hoặc trả trùng suất.

### [#10 · Sprint 9 (28/12 - 03/01): Đóng gói và diễn tập bảo vệ đồ án](https://github.com/hodong440-droid/smart-parking-management/issues/10)

**Ước lượng** · 10–14 giờ. **Phụ thuộc** · Kết quả #9 và danh sách giới hạn còn lại.

- [ ] **9.1** · Đồng bộ ERD, từ điển dữ liệu và tài liệu kiến trúc với migration cuối. Rà soát sơ đồ kiến trúc, Use Case theo vai trò và Sequence Diagram cho đặt chỗ, xe vào và thanh toán khi ra.
- [ ] **9.2** · Diễn tập bãi thường, bãi có sơ đồ và bãi khóa khi đang có khách.
- [ ] **9.3** · Quay video, rà soát dữ liệu công bố, chốt báo cáo, danh sách giới hạn và phiên bản bàn giao.

**Đầu ra** · Có bản demo tái lập, ERD, từ điển dữ liệu, hướng dẫn khôi phục, báo cáo và video với dữ liệu giả.

Cài từ checkout sạch, dùng cơ sở dữ liệu thử riêng, đối chiếu sổ thu và lượt xe sau mỗi kịch bản. Chỉ tạo tag khi có biên bản nghiệm thu và đã nêu rõ phần mô phỏng.

### [#11 · Kiểm chứng thực địa: Cổng, OCR và trạng thái ô đỗ](https://github.com/hodong440-droid/smart-parking-management/issues/11)

**Ước lượng** · 8–16 giờ sau khi có dữ liệu, chưa tính phát triển mô hình. **Phụ thuộc** · Quyền dùng dữ liệu, nhãn kiểm chứng và thiết bị. Thực hiện song song khi đủ điều kiện.

- [ ] **F.1** · Xác nhận cổng vào, ra và tuyến đúng chiều, ghi sai số theo mét.
- [ ] **F.2** · Đo ảnh và webcam với tối thiểu 30 mẫu có biển và 10 mẫu âm được phép dùng.
- [ ] **F.3** · Đối chiếu từng ô với nhãn độc lập theo thời gian, báo thiếu mẫu và sai lệch.

**Đầu ra** · Có báo cáo độc lập theo từng nguồn, thiết bị và điều kiện ánh sáng. Những phần chưa đo được ghi rõ.

Chốt ngưỡng trước khi đo. Dùng field-check.md, ocr-measure.cjs và evaluate.cjs. Tách synthetic, test và field. Bổ sung nguồn quan sát nếu chưa có bộ phát hiện ô. Chỉ công bố số liệu tổng hợp. Phụ thuộc dữ liệu được xác minh, không chặn demo mô phỏng.

## 3. Điều kiện bàn giao

- Bản demo cài được từ kho mới, có [hướng dẫn chạy](HUONG_DAN.md), dữ liệu giả lập và quy trình khôi phục. Thử riêng hai loại bãi cùng trường hợp tạm khóa.
- Đối chiếu [kết quả đã đo](specs/phase-b.md). Hiện 50/53 ca đạt lũy kế. TC-002-5, TC-006-1, TC-006-2 còn một phần. Không coi kết quả lũy kế là một lần chạy mới trên cùng bản.
- Bốn task 001-T003, 002-T002, 002-T010, 006-T002 được theo dõi tại #11. Điền [biên bản khảo sát](specs/field-check.md) khi có dữ liệu. Thiếu dữ liệu thực địa vẫn có thể bàn giao demo với giới hạn được công bố.
- Ghi rõ thanh toán, gia hạn và OTP mô phỏng. Đối chiếu trạng thái ô theo lượt tách riêng khỏi nhận diện tự động từ hình ảnh. Việc triển khai camera liên tục, thanh toán và SMS thật nằm ngoài phạm vi bàn giao đồ án.
