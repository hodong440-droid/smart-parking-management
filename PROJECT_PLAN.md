# SmartParking · Kế hoạch công việc đến khi bàn giao

[Trang dự án](README.md) · [Chi tiết Sprint 1–6](MoTaCongViec.md) · [Hồ sơ 12 tính năng](specs/README.md) · [Bảng nghiệm thu](specs/acceptance-register.md)

**Phụ trách** · Hồ Sỹ Đông. Kế hoạch cập nhật ngày 16/12/2026. Tuần 1–6 là hồ sơ bổ sung theo kế hoạch. Tuần 7–9 là lịch đề xuất. Ước lượng dưới đây tính theo giờ công cho một người, chưa phải thời gian thực tế.

Mã được công bố tập trung tại [04a6374](https://github.com/hodong440-droid/smart-parking-management/commit/04a6374279e7f00f10fc3ed4d76c56c721625f0f) và bộ kiểm thử tại [9ba1ee3](https://github.com/hodong440-droid/smart-parking-management/commit/9ba1ee34694d59c4e1615dbb39a1af587e3bda0a). Xem [liên kết từng Task với mã và hồ sơ](MoTaCongViec.md).

## 1. Lịch thực hiện và tiêu chí đóng việc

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

- [ ] **7.4** · Tái hiện và phân loại lỗi hai truy vấn OSRM gần và xa bằng tọa độ mẫu.
- [ ] **7.5** · Kiểm tra tuyến hợp lệ, vượt giới hạn, mất GPS, mất nền và sát giờ đóng.
- [ ] **7.6** · Kiểm tra giao diện điện thoại, máy tính và các thao tác bàn phím, ghi lại lỗi và kết quả thử lại.

**Đầu ra** · Danh sách vẫn sử dụng được. Tuyến hợp lệ hiển thị thời gian giữ. Khi thiếu tuyến, khách nhận hướng dẫn và không thể giữ theo thời gian tự suy đoán.

Đối chiếu BookingController, parking.js và route-probe.cjs. Dùng phản hồi giả lập cho các ca xác định và tách kết quả truy vấn mạng. Đính kèm thông số màn hình và kết quả TC-002-5, giữ riêng điều kiện thực địa.

### [#9 · Sprint 8 (21/12 - 27/12): Nghiệm thu liên chức năng và đối soát](https://github.com/hodong440-droid/smart-parking-management/issues/9)

**Ước lượng** · 12–18 giờ. **Phụ thuộc** · Bản ứng viên sau #8, dùng SQL thử riêng.

- [ ] **8.1** · Dựng SQL thử sạch và thử nâng cấp từ bản cũ, kiểm tra phương án khôi phục.
- [ ] **8.2** · Chạy lại 48 ca tính năng và 5 luồng xuyên suốt trên cùng bản ứng viên.
- [ ] **8.3** · Sửa lỗi, chạy lại ca liên quan, ghi bằng chứng và điều kiện chưa đạt.

**Đầu ra** · Một lượt đi qua cổng, thanh toán, bàn giao và xe ra để lại đúng một lịch sử. Số chỗ và sổ thu khớp nhau.

Dùng bộ kiểm thử Rules, PhaseOne, PhaseTwoThree, PhaseFour và Acceptance. Ghi mã commit, dữ liệu thử, kết quả trước và sau trong specs/acceptance-register.md. Chặn bàn giao khi sai quyền, sai phí, mất lượt hoặc trả trùng suất.

### [#10 · Sprint 9 (28/12 - 03/01): Đóng gói và diễn tập bảo vệ đồ án](https://github.com/hodong440-droid/smart-parking-management/issues/10)

**Ước lượng** · 10–14 giờ. **Phụ thuộc** · Kết quả #9 và danh sách giới hạn còn lại.

- [ ] **9.1** · Đồng bộ ERD, từ điển dữ liệu và tài liệu kiến trúc với migration cuối.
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

## 2. Điều kiện bàn giao

- Bản demo cài được từ kho mới, có [hướng dẫn chạy](HUONG_DAN.md), dữ liệu giả lập và quy trình khôi phục. Thử riêng hai loại bãi cùng trường hợp tạm khóa.
- Đối chiếu [kết quả đã đo](specs/phase-b.md). Hiện 50/53 ca đạt lũy kế. TC-002-5, TC-006-1, TC-006-2 còn một phần. Không coi kết quả lũy kế là một lần chạy mới trên cùng bản.
- Bốn task 001-T003, 002-T002, 002-T010, 006-T002 được theo dõi tại #11. Điền [biên bản khảo sát](specs/field-check.md) khi có dữ liệu. Thiếu dữ liệu thực địa vẫn có thể bàn giao demo với giới hạn được công bố.
- Ghi rõ thanh toán, gia hạn và OTP mô phỏng. Đối chiếu trạng thái ô theo lượt tách riêng khỏi nhận diện tự động từ hình ảnh. Việc triển khai camera liên tục, thanh toán và SMS thật nằm ngoài phạm vi bàn giao đồ án.
