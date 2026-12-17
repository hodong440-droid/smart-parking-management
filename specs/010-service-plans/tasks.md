# 010 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Xem và gia hạn

- [x] T001 [US1] Tạo sổ gia hạn qua Models/ServiceRenewal.cs và Data/AppDbContext.cs, thay đổi RenewPlan ở Controllers/OwnerController.cs. (FR-01)
- [x] T002 [US1] Thử hạn còn, hết hạn, cuối tháng, hai lần bấm và gói vừa bị ẩn. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 010.

## US2 · Đối soát gói

- [x] T003 [US2] Đồng bộ UpdateServicePlan và ExpireServicePlan trong Controllers/AdminController.cs, hiển thị nguồn ở Views/Admin/ServicePlans.cshtml và Views/Owner/Billing.cshtml. (FR-02)
- [x] T004 [US2] Kiểm tra chỉnh hạn, gia hạn cùng bãi, đối chiếu người thao tác và tổng tiền độc lập với báo cáo 009. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 010.

## Sprint 7 · A02 và A03

- [x] Độc lập bộ lọc sổ thu và bãi gia hạn. Tự chọn khi chỉ có một bãi. Báo giá lại khi đổi gói hoặc kỳ, chỉ bật xác nhận khi có kết quả của yêu cầu mới nhất.
- [x] Dùng cùng giờ Việt Nam và quy tắc hiển thị hạn cho chủ bãi và quản trị. Giữ nguyên kiểu dữ liệu hạn hiện có. [Kết quả #13 và #14](../phase-b.md#sprint-7).

<a id="b01"></a>

## Sprint 8 · B01 · 17/12/2026

[Issue #18](https://github.com/hodong440-droid/smart-parking-management/issues/18) · Mã và kiểm thử [362fe7f](https://github.com/hodong440-droid/smart-parking-management/commit/362fe7f3120fdd30d9ca7e5c58cc54c64341d80d) · Bổ sung ngoài 53 ca gốc.

- [x] T005 · Gói 30 ngày tính theo tháng lịch. Gói 7 và 90 ngày cộng theo ngày. Đồng bộ màn hình chủ bãi, quản trị và chứng từ mới.
- [x] T006 · Bắt buộc mã do máy chủ cấp cùng báo giá được bảo vệ. So lại chủ, bãi, gói, kỳ, đơn giá, hạn, từ chối thay đổi và trả chứng từ cũ khi gửi lại đúng yêu cầu.
- [x] T007 · Kiểm tra biên thời gian, thay đổi gói khi chờ, hai yêu cầu đồng thời và nguồn điều chỉnh quản trị trên SQL tách biệt.

### Bằng chứng

Trên bản 9d25733, bỏ mã yêu cầu vẫn nhận HTTP 302 thay vì 409 khi gửi với Accept application/json. Sau sửa, build Release không có cảnh báo hay lỗi, 99/99 kiểm tra quy tắc đạt. Thử ở mốc 5 phút và khi gói hết hạn sớm bằng đồng hồ giả lập.

Chạy [renewals.cjs](../../tests/Acceptance/renewals.cjs) trên SQL Express demo mới và localhost:5177, đạt 5/5 nhóm.

| Thử nghiệm | Quan sát |
|---|---|
| Thiếu mã, báo giá hỏng, đổi mã hoặc kỳ ngoài giới hạn | HTTP 409, giữ nguyên hạn và số chứng từ |
| Đổi giá, đổi độ dài kỳ, ẩn gói, đổi hạn | Báo giá cũ bị từ chối, không ghi thêm |
| Gửi đồng thời hai xác nhận cùng mã, mỗi kỳ 123.000đ | Hai yêu cầu thành công, một chứng từ 246.000đ cho hai kỳ 7 ngày. Báo giá của tab khác bị từ chối. Gửi lại đúng yêu cầu sau khi ẩn gói vẫn trả thành công, số dư không đổi |
| Gia hạn 31/01/2028 một tháng, tiếp theo 90 ngày | Lần lượt đến 29/02 và 29/05. Nhãn kỳ cũ vẫn đúng sau thay đổi danh mục |
| Gửi báo giá cũ từ biểu mẫu và điều chỉnh quản trị | Quay về Billing kèm thông báo. Quản trị cộng hai kỳ 7 ngày đến 12/06, chứng từ điều chỉnh bằng 0 |

Hồi quy trên database thử mới · sprint7.cjs đạt 24/24, verify-p2-p3.cjs và verify-p4.cjs hoàn tất thành công. Đã đối chiếu phí gửi xe tách biệt với gia hạn và điều chỉnh. Database thử đã được dọn sau khi chạy.

Chỉ dùng thanh toán mô phỏng, một máy chủ và dữ liệu thử. Chưa kiểm thử cụm nhiều máy, đổi kho khóa hoặc tích hợp thanh toán thật. Không sửa lược đồ và không suy luận độ dài kỳ cho chứng từ cũ thiếu thông tin.

<a id="b03"></a>
## Sprint 8 · B03 · 17/12/2026

[Issue #20](https://github.com/hodong440-droid/smart-parking-management/issues/20) · [Mã kiểm thử 49453e4](https://github.com/hodong440-droid/smart-parking-management/commit/49453e47ea6f4b55d5b7b6f2424e5f724705c95e)

- [x] Việt hóa nhãn trạng thái và bổ sung tên trường, tên bãi trong các biểu mẫu vận hành.
- [x] Phân biệt tính năng dự kiến và hiện cảnh báo vượt hạn mức khi đổi gói.
- [x] Kiểm tra trên SQL Server Express tách biệt và Edge với dữ liệu giả lập.

[Ca hạ gói](../../tests/Acceptance/plan-limits.cjs) đạt 4/4. Gán hai bãi cho cùng chủ, chọn bãi thường sức chứa 10 và hạ từ gói giá cao nhất xuống gói thấp nhất đã đặt hạn mức thử 1 bãi, 1 ô. Hai màn hình quản trị và báo giá của chủ bãi cùng hiển thị mức dùng 2/1 bãi, 10/1 ô như mong đợi. Sau xác nhận, mã gói mới đã lưu và cảnh báo vẫn hiển thị. Số dòng của ParkingLots, ParkingMapCells, Users, ParkingDevices và ParkingSessions không đổi. Phép so sánh này chỉ xác nhận số lượng, chưa đối chiếu từng trường của từng bản ghi.

Release không có lỗi hay cảnh báo. Rules đạt 101/101, kiểm tra 14 màn hình không phát hiện lỗi theo tiêu chí tự động. Đã chạy Sprint 7 (24/24), gia hạn (5 nhóm), đối soát (6 nhóm, gồm màn hình rộng 390 và 1440 px), tích hợp giai đoạn 2–4. OCR dùng mẫu tổng hợp. Chưa xác minh tại bãi thật hoặc với dữ liệu sản xuất.
