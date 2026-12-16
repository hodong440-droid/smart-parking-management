# Giai đoạn B · 16/12/2026

[Theo dõi nghiệm thu](acceptance-register.md) · [Kế hoạch](../PROJECT_PLAN.md) · [Biên bản thực địa](field-check.md)

**Lũy kế 50/53 ca đạt trong phạm vi demo.** Ba ca còn một phần là TC-002-5, TC-006-1 và TC-006-2. Số liệu này gồm bằng chứng trước đây và ba ca vừa hoàn tất, chưa chạy lại toàn bộ 53 ca trên cùng bản. Giữ 55/59 task gốc. Bốn task 001-T003, 002-T002, 002-T010 và 006-T002 chờ đo cổng, đường đi, ảnh và webcam. Các phần mềm khác tiếp tục phát triển với mẫu thay thế.

## Đã chạy

Build Release không lỗi, không cảnh báo. 72/72 kiểm tra Rules đạt. [Luồng Edge](../tests/Acceptance/phase-b.cjs) chạy trên SQL Server thử tách biệt. Đã dọn phiên thử. Không đổi schema, không cập nhật dữ liệu các bãi thật.

| Ca | Bằng chứng |
|---|---|
| TC-005-3 | Đưa xe vào bằng luồng cổng, chỉnh giờ vào trong SQL thử về 21 giờ 59 gần nhất. Edge hiển thị xe ở mốc 22 giờ. SQL có một lượt. Không thay đồng hồ máy. Bảng bàn giao dựng lại ba mốc từ dữ liệu hiện có, không phải biên bản ký nhận. |
| E01 | Cùng một lượt từ giữ suất qua OTP, đọc biển tổng hợp, xác nhận đến, vào, đổi giữa hai ô có đường đi, xem tuyến 2D tới ô mới, trả 20.000đ mô phỏng và ra. Không lưu ảnh. Thử từ chối quyền camera và xóa kết quả cũ khi đổi ảnh lỗi. |
| E05 | Ngắt phản hồi sau khi tạo suất, tải lại và xác minh lại. Mã và hạn giữ nguyên. Khóa nhân viên rồi thử biểu mẫu đã mở. Bị từ chối. Khách hủy suất một lần. |

**Ô đỗ** · Quan sát hai ô qua các lượt PARKING và PAID ở bốn mốc trước đổi, sau đổi, đã trả phí và đã ra. Khớp 8/8 với đáp án kịch bản gồm 3 có xe và 5 trống. Đây là phép thử trạng thái theo lượt. Chưa chạy mô hình phát hiện xe từ hình ảnh. Ô bảo trì và suất giữ chưa gán ô không phải bằng chứng có xe vật lý.

**Định tuyến trước khi sửa [#8](#routing)** · [Kiểm tra API](../tests/Acceptance/route-probe.cjs) từ chối thiếu tọa độ với HTTP 400. Lộ trình mẫu 12 phút cho giữ 17 phút. Hai truy vấn bằng tọa độ mẫu gần và xa đều không nhận được tuyến khả dụng, ứng dụng không cấp thời gian giữ. Kết quả kiểm tra lại có trong mục #8 bên dưới. Chưa lấy GPS cá nhân. Giao diện yêu cầu vị trí mới, báo sai số GPS khi có và cho biết việc gửi tọa độ tới OSRM. Ghim kéo tay chỉ dùng chỉ đường.

## OCR trên dữ liệu giả lập

[Đo qua giao diện nhân viên](../tests/Acceptance/ocr-measure.cjs) với Edge và Tesseract tại máy. Canvas vẽ chữ Arial theo mẫu lặp giữa các nhóm. Không có cảnh xe, góc chụp phức tạp hay biển thật. Lần đầu 537 ms, loại khỏi trung vị thời gian nhưng vẫn tính đúng sai.

| Điều kiện | Đúng toàn biển hoặc đúng âm | Trung vị sau lần đầu (ms) |
|---|---:|---:|
| Một dòng | 10/10 | 111 |
| Hai dòng | 10/10 | 135,5 |
| Tương phản thấp | 5/5 | 104 |
| Làm mờ | 5/5 | 111 |
| Trống hoặc chữ không phải biển | 10/10 | 66,5 |

30/30 khớp toàn biển, 0/10 nhận nhầm ở mẫu âm. Không suy rộng sang camera thật. Không bật webcam trong đợt này. Khi bắt đầu đọc mới, giao diện xóa cả số điện thoại và lựa chọn lưu ảnh của lượt trước để tránh gán nhầm. Nhập điện thoại sau khi đọc.

## Dựng lại và tích hợp nguồn mới

Dùng [môi trường thử giai đoạn A](phase-a.md) với Edge, Playwright, biến đăng nhập thử và localhost cổng 5177. Dùng database mới cho mỗi nhóm có đổi mật khẩu. Chạy từ thư mục gốc.

- Seed `--seed-demo --balanced` rồi chạy `node tests/Acceptance/phase-b.cjs`.
- Trên bộ seed riêng chạy `node tests/Acceptance/route-probe.cjs`. Chỉ đặt `SP_SAMPLE_ROUTING=yes` khi cho phép gửi các điểm công cộng mẫu. Chạy `node tests/Acceptance/ocr-measure.cjs` để tạo bộ chữ trong bộ nhớ. Bỏ biến SP_OCR_MANIFEST khi chạy mẫu.
- Chạy `node tests/Acceptance/evaluate.test.cjs` không cần máy chủ. Đã thử nhãn đúng, sai, thiếu, trùng, sai nguồn, tọa độ ngoài miền và khoảng cách đã biết. Đây là kiểm thử công thức. Chưa có số đo sai số cổng thực địa.

### Dữ liệu và ranh giới tích hợp

Mỗi lô chỉ dùng một nguồn. `synthetic` cho dữ liệu tạo bằng mã, `test` cho kịch bản kiểm thử hoặc dữ liệu công khai có quyền sử dụng, `field` cho dữ liệu khảo sát có xác minh. Người phụ trách lưu nguồn, quyền sử dụng, thời gian, thiết bị và phiên bản mô hình ngoài Git. Nhãn nguồn do người nhập khai báo, công cụ không xác minh giấy phép. Đợt này không lấy bộ dữ liệu bên ngoài.

Ảnh và khung hình webcam đã dùng chung hàm recognize trong plate.js. Nguồn video tương lai có thể lấy khung hình theo thời điểm và chuyển thành ảnh cùng định dạng. Để đo ngoại tuyến, đặt SP_OCR_MANIFEST trỏ đến JSON bên ngoài repo cùng thư mục với tệp được phép dùng. Ví dụ định dạng giả lập sau chỉ mô tả cấu trúc.

```json
{"source":"synthetic","items":[{"file":"anh01.png","group":"single","expected":"37A12345"},{"file":"nen.jpg","group":"negative","expected":""}]}
```

Nhóm hợp lệ gồm single, double, dim, blur, negative. Dùng tên tệp đơn giản, ảnh PNG, JPEG hoặc WebP. So đáp án chuẩn với kết quả trước sửa tay. Báo riêng từng thiết bị và lần chạy. Chưa chạy với tệp ngoài.

Đối với ô và cổng, bộ chuyển đổi từ camera, video, cảm biến hoặc bản đồ xuất quan sát để [bộ đánh giá](../tests/Acceptance/evaluate.cjs) đọc độc lập. Không ghi kết quả tự động vào lượt, thanh toán hoặc số chỗ trống. Dùng `node tests/Acceptance/evaluate.cjs reference.json observations.json`. Hai tệp cùng cấu trúc, cùng batch và source. Một bên do người kiểm chứng lập độc lập, một bên do hệ thống xuất. Ví dụ cấu trúc giả lập cho một bên.

```json
{"source":"synthetic","batch":"demo01","rows":[
  {"id":"lot1-A2-frame001","kind":"slot","value":true},
  {"id":"lot1-in-01","kind":"gate","value":{"lat":18.67,"lng":105.69}}
]}
```

- Ghép bằng mã duy nhất gồm bãi, ô hoặc chiều cổng và mốc quan sát đồng bộ. Thiếu dự đoán được đếm riêng. Mã lạ, trùng hoặc lệch loại bị từ chối.
- Với ô, true là có xe. Đếm TP, TN, FP, FN. Accuracy tính trên tất cả nhãn, recall gồm cả lần bỏ trống dự đoán có xe trong mẫu số. Precision tính trên dự đoán có xe. Mẫu số bằng 0 trả null.
- Với cổng, đối chiếu tọa độ WGS84 của ghim với điểm khảo sát bằng Haversine. Báo số thiếu, trung bình, phân vị 95 và lớn nhất theo mét trên cặp đủ dữ liệu. Đo riêng chiều vào và ra. Độ gần không chứng minh tuyến lái xe đúng chiều.
- Trước thử thực địa cần quyền sử dụng ảnh, đáp án độc lập, đồng bộ giờ, vùng quan sát từng ô, xác nhận cổng và chiều lưu thông. Chưa tích hợp luồng video liên tục hay bộ phát hiện ô tự động. Chốt ngưỡng nghiệm thu trước đợt đo thực địa.

<a id="sprint-7"></a>

## Sprint 7

Ngày 16/12/2026, đối chiếu bản gốc `0fcc8b3` và mã ứng dụng sau sửa `417aa0c`. Dữ liệu giả lập, SQL Server Express tách biệt, Edge không giao diện ở cổng 5177. Không dùng ảnh thực địa, webcam hay SMS thật. Không thay đổi mẫu số 53 ca.

| Issue và bản sửa | Tái hiện trên bản cũ | Kết quả kiểm tra sau sửa |
|---|---|---|
| [#12](https://github.com/hodong440-droid/smart-parking-management/issues/12) · `f42c9a1` | Bãi 24/7 nhận suất đã đến và quá hạn 8 phút, sự cố vẫn mở. | Cổng từ chối, giữ ARRIVED và chưa tạo lượt. Nhân viên không được trả suất đã chuyển cấp. Sai bãi bị từ chối. Hai xác nhận đồng thời trả 302 và 409, SQL ghi một lượt, suất USED và sự cố RESOLVED. Trường hợp chưa vào chỉ trả suất một lần. |
| [#13](https://github.com/hodong440-droid/smart-parking-management/issues/13) · `417aa0c` | Lọc bãi 2, nút so sánh vẫn trỏ bãi 1. | Một bãi tự chọn. Nhiều bãi yêu cầu chọn rõ. Mở báo giá bãi 1, đóng, đổi thứ tự và chọn bãi 2, đổi sang 3 kỳ. SQL chỉ có một chứng từ theo mã yêu cầu, đúng bãi và số tiền. Hạn bãi 1 giữ nguyên. |
| [#14](https://github.com/hodong440-droid/smart-parking-management/issues/14) · `f0632a8` | Còn 12 giờ nhưng bị báo hết hạn. | Chủ bãi và quản trị đều thấy giờ còn lại. Quy tắc kiểm tra 24 giờ, 12 giờ, 1 phút, 1 giây, đúng và sau hạn. |

### Cách chạy lại

- Build Release và chạy `dotnet run --project tests/Rules -c Release`. Đã đạt 82/82, gồm kiểm tra biên thời gian tại cổng trước hạn một giây, đúng hạn và sau hạn.
- Dùng môi trường thử như [kiểm thử tích hợp](../tests/PhaseTwoThree/verify-p2-p3.cjs) với SQL mới theo mẫu `SmartParking_Test_P23_<8HEX>`, migrate và seed demo mặc định. Chạy [sprint7.cjs](../tests/Acceptance/sprint7.cjs) riêng với Playwright và Edge. Bài thử đổi chủ bãi và khóa tài khoản mẫu, không chạy chung dữ liệu với các bộ khác. Đã đạt 24/24 tại `9ba2ea7`. Khi mô phỏng bãi tạm khóa, xác nhận nhận xe bị từ chối. Đặt bãi về trạng thái mở vẫn chặn nhận thường với suất treo. Hai vai trò cùng thấy gói đã hết hạn và xe không còn phí phải trả vẫn ra được.
- Chạy nối tiếp `verify-p2-p3.cjs` và `verify-p4.cjs` trên một database thử mới. Cả hai hoàn tất thành công, gồm kiểm tra thao tác đồng thời và đối chiếu ô.
- Trên các database mới, `home.cjs` và `screens.cjs` đạt, danh sách lỗi giao diện rỗng. Với seed cân bằng, `phase-b.cjs` đạt cả bốn nhóm gồm OCR trên ảnh chữ tổng hợp, hành trình đến khi ra, giao ca và khôi phục khi mất phản hồi.

### Giới hạn

Giờ Việt Nam cho hạn gói dùng UTC+7, giữ nguyên cột giờ địa phương. Đã so cùng một thời điểm với hai độ lệch UTC và UTC+7 trong kiểm thử quy tắc. Chưa đổi múi giờ hệ điều hành hoặc chạy hai máy khác múi giờ. Các mốc chính xác từng giây được thử ở hàm quy tắc, không giả định trình duyệt gửi đúng mili giây. Việc xác nhận xe tại cổng tính giờ từ lúc chủ bãi duyệt khi bãi đang mở, không tự truy thu thời gian trước đó. Các phép đo thực địa thuộc #11.

<a id="routing"></a>

## #8 · Định tuyến và giao diện khi mất dịch vụ ngoài

**16/12/2026** · Máy chủ `36e87ad`, giao diện `d2645d5`, SQL Express dùng database thử mới, seed demo mặc định. Edge 159 chạy tại localhost:5177. Không truy cập vị trí cá nhân. Đã dừng máy chủ thử và dọn dữ liệu thử sau mỗi lượt.

### 7.4 · Kiểm tra mạng

Ở bản `5ddbf64`, cả hai yêu cầu qua ứng dụng đều thất bại. Đối chiếu cùng URL gần bằng HttpClient cho HTTP 403 dạng HTML khi thiếu User-Agent và HTTP 200 dạng JSON khi có tên ứng dụng. Trước sửa, ứng dụng đọc JSON trước khi xét trạng thái HTTP nên chỉ báo lỗi mạng chung. Sau sửa, có tên ứng dụng, mỗi tiến trình chỉ gửi một yêu cầu OSRM tại một thời điểm và cách nhau tối thiểu 1,1 giây giữa hai lần bắt đầu.

Chạy [route-probe.cjs](../tests/Acceptance/route-probe.cjs) với SP_SAMPLE_ROUTING=yes. Tọa độ xuất phát và cổng đều là mẫu. Kết quả dưới đây là một lần đo qua API, tính từ lúc bắt đầu truy vấn gần. Bài thử chủ động nghỉ 1.300 ms giữa hai yêu cầu.

| Điểm mẫu | Đường lái xe | Thời gian xe chạy | Giữ suất | Phản hồi API | Lũy kế |
|---|---:|---:|---:|---:|---:|
| Gần | 2.126 m | 204 giây | 10 phút | 892 ms | 892 ms |
| Xa | 11.618 m | 701 giây | Không | 1.074 ms | 3.272 ms |

### 7.5 · Quy tắc và lỗi dịch vụ

- Build Release không lỗi hay cảnh báo. 91/91 kiểm tra quy tắc đạt. Đúng 5.000 m và 900 giây cho giữ 20 phút. Vượt từng ngưỡng, dữ liệu âm, thiếu trường hoặc phản hồi HTML không được dùng để cấp suất. Tuyến mẫu 720 giây cho giữ 17 phút. Sát giờ đóng không cho giữ nếu không đủ thời gian.
- [routes-ui.cjs](../tests/Acceptance/routes-ui.cjs) dùng vị trí và phản hồi giả lập, chặn dịch vụ ngoài. Kiểm tra khi GPS bị từ chối, mất nền, mất mạng định tuyến, dữ liệu sai, sắp đóng cửa và chuyển sang mẫu khi yêu cầu trước đang chạy. Danh sách vẫn tìm được. Thời gian giữ chỉ lấy từ máy chủ.
- TC-002-5 vẫn một phần. Chưa xác minh chiều tới cổng bằng xe thật. Không đổi tỷ lệ lũy kế 50/53. Định tuyến có mạng ở trên và mô phỏng trên trình duyệt là hai phép thử riêng.

### 7.6 · Giao diện

So vị trí cạnh dưới nút giữ đầu tiên từ đầu trang, dùng cùng ba tuyến mô phỏng đủ điều kiện. Một lần bấm mở mẫu nhập thông tin, chưa giữ chỗ cho tới khi xác minh.

| Khung nhìn CSS | Trước | Sau | Số px cần cuộn sau sửa |
|---|---:|---:|---:|
| 360 × 800 | 996 | 753 | 0 |
| 390 × 844 | 948 | 730 | 0 |
| 1440 × 900 | 976 | 779 | 0 |
| 720 × 450 | 1.006 | 836 | 386 |

Khung 720 × 450 mô phỏng diện tích hiển thị ở mức 200% của 1440 × 900. Không tràn ngang. Đã thử Tab từ tìm kiếm sang sắp xếp, Enter mở hộp thoại và Escape đóng, trả tiêu điểm về nút giữ. Đã kiểm tra vùng thông báo cập nhật role=status và nội dung thay đổi. Chưa nghe bằng trình đọc màn hình thực hoặc thử trên điện thoại vật lý.

Khi đo trong hiệu ứng đổi màu, nút GPS có lúc chỉ đạt 3,17:1. Sau khi bỏ hiệu ứng chuyển màu của nút tìm kiếm, kiểm tra lại cho kết quả 6,69:1 ở nút GPS, 5,68:1 ở nút giữ, 6,46:1 ở trạng thái còn suất và 6,11:1 ở thông báo. Đây là bốn điểm đo với màu CSS của giao diện mẫu.

Cả 7 nhóm của routes-ui.cjs và bộ home.cjs đạt sau sửa. Ở trang chỉ đường, khi chặn cả nền bản đồ, tìm kiếm bên ngoài và máy chủ định tuyến, tìm “Vinh” vẫn hiện bãi nội bộ. Chọn bãi hiển thị thông báo chỉ có khoảng cách thẳng, chưa có tuyến, không có nút giữ từ ghim. Trước đợt chỉnh riêng trang chỉ đường, screens.cjs và phase-b.cjs cũng đã đạt trên dữ liệu mẫu, gồm khôi phục khi mất phản hồi.
