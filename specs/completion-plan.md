# SmartParking · Kế hoạch hoàn thiện đồ án

Lập ngày 15/12/2026 · [Báo cáo hiện trạng](review-2026-12-15.md) · [Quyết định nghiệp vụ](decisions.md) · [Theo dõi nghiệm thu](acceptance-register.md)

**Mục tiêu bàn giao** là trình diễn được hành trình khách ở cả hai loại bãi, chứng minh quyền theo bãi, giải thích được từng khoản thu và xử lý được sự cố mà không làm mất lượt hoặc trả trùng suất. Giữ nền ASP.NET Core MVC, EF Core và SQL Server hiện tại.

[Giai đoạn B](phase-b.md) · Lũy kế 50/53 đạt, 3 ca một phần. Tiếp tục phát triển bằng dữ liệu giả lập và kiểm thử riêng trong khi chờ đối chiếu thực địa.

## Phạm vi và thời lượng

[Giai đoạn 1](phase-1-report.md) đã đạt 8 ca kiểm thử của 003 và 011. [Giai đoạn 2, 3 và phần mã Giai đoạn 4](phase-2-3-report.md) đã hoàn tất toàn bộ 004, 005, 007, 008, 009, 010, 012 cùng các mục tích hợp của 001, 002, 006. Tổng cộng **55/59 task** theo tính năng đã được đánh dấu xong có bằng chứng. Chỉ còn **4 task thực địa** ở Giai đoạn 4 (tọa độ GPS cổng thật `001-T003`, `002-T002` và đo bộ ảnh thực / webcam thật `002-T010`, `006-T002`). Giai đoạn 5 và 6 bổ sung rà soát UI và nghiệm thu bàn giao.

| Giai đoạn | Kết quả cần bàn giao | Task đang mở | Ngày công | Mốc cộng dồn |
|---|---|---:|---:|---:|
| 1 | Quyền đúng bãi, thu hồi phiên, nhật ký | 0 | 3–4 | 3–4 |
| 2 | Duyệt và khóa bãi, bàn giao ca, xử lý sự cố | 0 | 4–6 | 7–10 |
| 3 | Giá theo lượt, hai sổ đối soát và báo cáo | 0 | 5–7 | 12–17 |
| 4 | GPS, OCR, cổng, sơ đồ 2D/3D (còn 4 mục đo thực địa/webcam) | 4 | 4–6 | 16–23 |
| 5 | Giao diện nhất quán trên máy tính và điện thoại | Công việc chung | 2–3 | 18–26 |
| 6 | Chạy lại bộ nghiệm thu, sửa lỗi và diễn tập bàn giao | Công việc chung | 3–4 | 21–30 |

Ước lượng sơ bộ cho một người làm toàn thời gian, 5 ngày mỗi tuần, tận dụng mã đã có. Khoảng 21–30 ngày công, trải qua 5–6 tuần làm việc. Đã tính kiểm thử từng phần và một vòng sửa lỗi cuối. Chưa tính thời gian chờ đi thực địa, thay mô hình OCR nếu kết quả quá thấp hoặc thay đổi phạm vi. Cập nhật ước lượng sau giai đoạn 2 và sau thử nghiệm OCR đầu tiên.

## Cách bắt đầu

Trong ngày đầu của giai đoạn 1, ghi nhận phiên bản làm việc gồm cả các tệp Git chưa theo dõi. Rà soát tệp cấu hình riêng trước khi tạo mốc lưu mã. Dựng database thử riêng với hai chủ, ba bãi, nhân viên từng bãi và dữ liệu giả theo [bộ kiểm thử](testing.md). Chạy build và 22 kiểm thử Rules để có kết quả gốc. Tạo ca hồi quy cho thao tác sai bãi, thu hồi phiên và giá 65 phút trước khi sửa.

Cũng trong giai đoạn 1, thử khả năng mở webcam theo sự đồng ý của người dùng, xác định cổng có thể kiểm chứng và thử thiết bị thiếu WebGL. Các phép thử sớm giúp phát hiện hạn chế thiết bị. Nghiệm thu chính thức các phần này vẫn thuộc giai đoạn 4.

## 1 · Phân quyền và nhật ký

**Phụ thuộc** · Mốc mã và database thử. **Phạm vi** · [003](003-access-control/tasks.md) T001–T004 và [011](011-admin-audit/tasks.md) T001–T004.

1. Viết kiểm thử theo [ma trận quyền](permissions.md) cho khách chưa đăng nhập, đúng vai trò sai bãi, tài khoản vừa khóa và yêu cầu từ màn hình cũ. Ràng buộc đối tượng với bãi ở thao tác quản trị.
2. Chuyển dần cơ chế băm mật khẩu khi xác thực hợp lệ. Bỏ mật khẩu mặc định dùng chung và thông báo hiện mật khẩu rõ. Thu hồi phiên cũ khi cấp lại hoặc đổi mật khẩu.
3. Bổ sung AuditEvents và dịch vụ ghi sự kiện trong giao dịch. Ghi người thực hiện, bãi, đối tượng, thay đổi tối thiểu, lý do và thời điểm. Lọc quyền xem, loại bỏ OTP, mã vé, ảnh và bí mật. Các giai đoạn 2–3 bổ sung sự kiện nghiệp vụ tương ứng.

**Nghiệm thu** · TC-003 và TC-011. Kiểm tra trạng thái SQL trước và sau yêu cầu bị từ chối. Một giao dịch đã hoàn tất chỉ có một sự kiện thành công cho mỗi hành động, giao dịch bị hoàn tác không sinh sự kiện thành công. Tài khoản cũ vẫn đăng nhập được khi đủ điều kiện.

## 2 · Bãi, ca trực và ngoại lệ

**Phụ thuộc** · Quyền và nhật ký giai đoạn 1. **Phạm vi** · [004](004-lot-management/tasks.md), [005](005-staff-shifts/tasks.md), [012](012-exceptions/tasks.md) mỗi nhóm T001–T004 và [002](002-nearby-reservation/tasks.md) T006.

1. Giới hạn chuyển trạng thái hồ sơ. Bãi bị từ chối phải gửi lại qua duyệt. Dùng chung giao dịch khi tạm khóa, đặt chỗ và nhận xe. Kiểm tra vị trí, sức chứa, ngoại lệ khi mở lại.
2. Thực hiện D03. Khi khóa, loại bãi khỏi tìm kiếm kể cả trang đang mở. Từ chối đặt và nhận mới, cho xe bên trong tra phí, trả tiền và ra. Báo trạng thái khóa khi khách tìm lại mã. Cho nhân viên giải quyết từng HELD có lý do. ARRIVED chưa xác minh vẫn chiếm suất.
3. Tạo hàng đợi sự cố Incidents. Xử lý mất phản hồi, xe ở lâu, chênh ô và hai người cùng giải quyết. Một sự cố có tối đa một kết luận hiệu lực. Không tự đóng lượt hoặc tự ghi bù tiền.
4. Kiểm tra hạn mức bãi đích khi chuyển nhân viên. Bàn giao xe chưa ra, PAID, ARRIVED và sự cố đang mở qua các mốc 06, 14, 22 giờ. Đề xuất lưu lịch sử phân công trong StaffAssignments nếu cần truy theo thời điểm.

**Nghiệm thu** · TC-004, TC-005, TC-012, TC-002-5 và E03. Mô phỏng tạm khóa đúng lúc xác nhận OTP, lúc nhận xe và khi cả HELD, ARRIVED, PARKING, PAID cùng tồn tại. Đối chiếu số suất sau thao tác lặp. Chạy lại E03 sau khi thay giá ở giai đoạn 3.

## 3 · Tính phí, thanh toán và gia hạn

**Phụ thuộc** · Giao dịch, quyền và nhật ký đã ổn định. **Phạm vi** · [008](008-fees-payments/tasks.md), [009](009-reporting/tasks.md), [010](010-service-plans/tasks.md) mỗi nhóm T001–T004 và [002](002-nearby-reservation/tasks.md) T011.

1. Áp dụng D01 cho lượt mới. Lưu đơn giá, đơn vị, phút miễn, trần, hạn ra và phiên bản quy tắc lúc vào. Trừ miễn một lần, làm tròn phần dư theo đơn vị và áp trần từng 24 giờ tính từ lúc vào. Duy trì cách cũ cho lượt đã mở trước chuyển đổi, không tính lại lượt đã đóng.
2. Đồng bộ bảng giá, báo giá 5 phút, màn hình khách và cổng. Mỗi mã thanh toán chỉ ghi nhận một lần. Đánh dấu nguồn mô phỏng. Sau hạn ra chỉ thu chênh lệch dương.
3. Đối soát phí xe theo từng lượt và toàn bộ giao dịch COMPLETED. Báo cáo ngày và ca dùng thời điểm trả của từng giao dịch, lọc theo bãi trước khi tính tổng và phân trang. Đưa khoản cũ 50.000đ thiếu chứng từ vào danh sách chênh lệch. Không tự tạo chứng từ để ép số khớp.
4. Theo D02, tạo ServiceRenewals riêng cho gia hạn mô phỏng. Lưu mã yêu cầu duy nhất, giá và kỳ, hạn cũ và mới, người thực hiện, nguồn và kết quả. Chỉnh hạn thủ công có lý do, không tính doanh thu. Số liệu trước triển khai chỉ là mốc đầu kỳ.

**Nghiệm thu** · TC-008, TC-009, TC-010, E02 và E04. Đạt 7/7 ví dụ D01 cho phiên bản mới, gồm 65 và 75 phút đều 25.000đ, 75 phút 1 giây là 50.000đ. Đổi đơn giá không đổi phí lượt mới đã vào. Hai khoản 25.000đ và 10.000đ khác ngày nằm đúng ngày. Gửi lại gia hạn không tăng kỳ lần hai. Hai sổ độc lập và mọi chênh lệch có thể giải thích.

## 4 · Định vị, camera và sơ đồ

**Phụ thuộc** · Luồng nhận xe và giá đã thống nhất. **Phạm vi** · [001](001-lot-availability/tasks.md) T003, T008 · [002](002-nearby-reservation/tasks.md) T002, T010 · [006](006-gate-ocr/tasks.md) và [007](007-indoor-map/tasks.md) mỗi nhóm T001–T004.

1. Xác minh từng tọa độ cổng, sức chứa và đường lái xe. Không gỡ nhãn mẫu khi chưa đủ bằng chứng. Thử từ chối GPS, lỗi định tuyến, sát giới hạn 5 km và 15 phút. Kiểm tra không thể dùng điểm tìm kiếm để giữ.
2. Dùng ảnh có quyền sử dụng. Đề xuất tối thiểu 30 ảnh biển một dòng và hai dòng dưới nhiều điều kiện cùng 10 ảnh không biển. Thử cả tải tệp và webcam. Ghi tỷ lệ đúng toàn biển trước sửa, sai, không đọc được, nhận nhầm và thời gian trung vị cho từng nhóm. Nếu chưa có thiết bị hoặc mẫu phù hợp, ghi rõ phần bị chặn. Không công bố độ chính xác dựa trên ảnh chữ dựng sẵn.
3. Đồng bộ quy tắc nhận xe giữa API và giao diện nhân viên. Bảo toàn ảnh khi ghi nhận đến, yêu cầu lý do sửa, cho nhập tay khi camera lỗi. Kiểm tra mã sai bãi, xe vãng lai, quá hạn ra và gửi lặp.
4. Khởi tạo tuyến và lưới 2D độc lập với WebGL. Khi thiếu 3D, tự hiển thị 2D kèm hướng dẫn. Thử dốc nối tầng, ô cô lập, hai xe tranh ô và bảo trì đồng thời. Chỉ bổ sung lịch sử SlotAssignments nếu cần truy vết ô sau khi ra.

**Nghiệm thu** · TC-001, TC-002, TC-006, TC-007, E01 và E05. Lượt có mã dẫn đúng ô sau đổi, không trừ hai lần. Khi thiếu WebGL vẫn có đường đến ô. Không mở lượt chỉ bằng kết quả OCR. Lưu báo cáo thực địa riêng với giới hạn mẫu và các trường hợp cần nhập tay.

## 5 · Hoàn thiện giao diện

Áp dụng [quy chuẩn UI](ui.md) ngay khi sửa từng tính năng. Giai đoạn này rà soát liên màn hình sau khi các luồng ổn định.

- [x] UI01 · Khách thấy rõ loại bãi, giá, thời gian miễn, hạn giữ, mã đặt và quy trình tra phí bằng OTP. Không nhầm mô phỏng với dữ liệu thật.
- [x] UI02 · Nhân viên thấy đúng bãi, ô, trạng thái chờ ra, ngoại lệ và hành động cần xác nhận. Chủ bãi và quản trị nhìn rõ phạm vi báo cáo và hai nguồn thu.
- [ ] UI03 · Kiểm tra 390, 768 và 1.360 px, bàn phím, trả focus, phóng to 200%, QR dài, dữ liệu rỗng, mạng lỗi, thiếu GPS và camera. Ghi hình minh họa đã ẩn thông tin khách.

**Nghiệm thu** · Hoàn tất tìm bãi, đặt, nhận và trả xe bằng các màn hình tương ứng. Không có nút chính bị che, lỗi tràn ngang toàn trang hoặc thông báo chỉ dựa vào màu. Xử lý lỗi không làm người dùng vô tình gửi lặp.

## 6 · Nghiệm thu và bàn giao

- [x] QA01 · Dựng bản sạch, kiểm tra đủ mã, thư viện cục bộ, hai bộ migration từ trống và từ bản thử có lịch sử, cùng hướng dẫn chạy. Kiểm tra build, EF và Rules kể cả các ca mới.
- [ ] QA02 · Chạy lại 48 ca theo tính năng và 5 luồng E01–E05 trên cùng phiên bản ứng viên. Ghi từng kết quả ở [bảng nghiệm thu](acceptance-register.md). Không suy kết quả 53 ca từ 22 kiểm thử Rules.
- [ ] QA03 · Sửa, kiểm tra lại ca lỗi và luồng liên quan. Chưa nghiệm thu đầy đủ nếu có ca bị chặn, sai quyền, sai phí, ghi trùng hoặc mất lượt. Tách tình trạng demo khỏi kiểm chứng thực địa.
- [ ] QA04 · Cập nhật ERD, từ điển dữ liệu, đặc tả, hướng dẫn và danh mục tệp bàn giao. Diễn tập một lượt bãi thường, một lượt có sơ đồ và một ca tạm khóa. Chuẩn bị dữ liệu giả, ảnh mẫu và cách phục hồi bản demo.

## Kế hoạch SQL và khôi phục

| Đợt | Thay đổi dự kiến | Kiểm tra trước khi chuyển |
|---|---|---|
| 1 | Users và AuditEvents | Đăng nhập tài khoản cũ, từ chối phiên hết quyền, nhật ký không chứa bí mật |
| 2 | Incidents, lý do chuyển trạng thái và lịch sử phân công nếu cần | Bảo toàn xe, suất, ô và phiên đang hoạt động. Không suy diễn lịch sử thiếu |
| 3 | ParkingSessions, PaymentTransactions và ServiceRenewals | Bảo toàn tổng tiền cũ, gắn cờ nguồn chưa rõ, đối chiếu từng giao dịch và hạn gói |
| 4 | Lịch sử ô nếu cần | Không suy ngược ô cũ, không thay đổi năng lực tiếp nhận |

Mỗi đợt dùng migration riêng. Thử trên SQL Server tách biệt trước. Đọc SQL sinh ra, kiểm tra nâng cấp từ dữ liệu cũ và cài từ trống. Khi đến bước cập nhật SmartParking_Local, tạm ngừng ghi, sao lưu mới có checksum, xác minh và lập bảng trước/sau cho số bãi, ô, suất, lượt, tiền và hạn gói. Nếu sai, dừng phát hành, giữ giao dịch mới, khôi phục bản sao vào database riêng để so sánh với mã tương ứng. Không ghi đè dữ liệu mới hoặc sửa SmartParking_Dev và SmartParkingDB.

## Báo cáo sau mỗi giai đoạn

Ghi phiên bản, task có bằng chứng, ca đạt hoặc chưa đạt, lỗi còn lại, thay đổi SQL, rủi ro và ước lượng còn lại. Cập nhật trạng thái task tại đúng thư mục tính năng. Các lựa chọn đang mở về giờ trực, mất mã, hạn gói, lưu nhật ký và tiêu chí OCR theo [sổ quyết định](decisions.md). Không mở rộng sang SMS thật, thu tiền thật hay điều khiển thiết bị vật lý trong kế hoạch này.
