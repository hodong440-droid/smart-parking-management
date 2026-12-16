# SmartParking · Bảng theo dõi nghiệm thu bản bàn giao

[Kế hoạch hoàn thiện](../PROJECT_PLAN.md) · [Đầu vào và kết quả mong đợi](testing.md) · [Bằng chứng lần rà soát trước](https://github.com/hodong440-droid/smart-parking-management/blob/60179f6e55e26a7105a33986cc3024e69a744d90/specs/review-2026-12-15.md)

Lũy kế đến 16/12/2026 · 50/53 đạt · [GĐ B](phase-b.md) · Bản gốc d2065c5 · [Điều kiện chạy và giới hạn](release-check.md). Đạt là đạt hành vi demo với dữ liệu giả tương đương. Một phần là đã thử thành phần, còn thiếu điều kiện hoặc chuỗi thao tác đầy đủ.

[R](../tests/Rules/Program.cs) quy tắc · [P](../tests/PhaseOne/access-audit.cjs) quyền và [mã xe](../tests/PhaseOne/vehicle.cjs) · [G](../tests/PhaseTwoThree/verify-p2-p3.cjs) vận hành và sổ thu · [M](../tests/PhaseFour/verify-p4.cjs) cổng và sơ đồ · [UI](../tests/Acceptance/screens.cjs) Edge · [B](../tests/Acceptance/boundaries.cjs) OTP và tranh suất.

| Mã | Kiểm tra sớm ở giai đoạn | Nội dung | Kết quả bản bàn giao | Thực tế và bằng chứng |
|---|---:|---|---|---|
| TC-001-1 | 4 | Hiển thị bãi | Đạt | UI+G · Ẩn bãi chờ duyệt và tạm khóa, tìm theo tên khi chặn GPS, kiểm tra tọa độ mẫu. |
| TC-001-2 | 4 | Công suất | Đạt | R · 20 chỗ, 14 xe, 3 suất giữ. Số còn nhận 3 → 3 → 4. |
| TC-001-3 | 4 | Lưới lỗi | Đạt | R+M · Loại ô bận, bảo trì, cô lập, còn 3. Nhập lưới lỗi giữ nguyên số ô. |
| TC-002-1 | 4 | Giới hạn | Đạt | R · 5.000 m, 900 giây giữ 20 phút. Vượt từng ngưỡng bị chặn. |
| TC-002-2 | 4 | Tranh suất cuối | Đạt | B · Hai yêu cầu tranh một suất, một thành công. Thử lại cùng mã và hạn. |
| TC-002-3 | 4 | Hạn và OTP | Đạt | B · Chặn OTP sai và OTP khôi phục đã dùng. Khôi phục đúng hạn, hủy lặp còn 0 suất giữ. |
| TC-002-4 | 4 | Hạn tại cổng | Đạt | R · Trước hạn một giây được đến. Đúng hạn bị chặn. Gửi lặp không gia hạn. |
| TC-002-5 | 2 | Điểm tìm kiếm | Một phần | R + GĐ B · Đã thử ngưỡng 10 km, sát giờ đóng và thiếu tọa độ. [#8](phase-b.md#routing) · Sau sửa OSRM trả tuyến gần cho giữ 10 phút và tuyến xa không cho giữ. Chưa đối chiếu ngoài đường. |
| TC-003-1 | 1 | [AC-01 · Đăng nhập đúng phạm vi](003-access-control/spec.md) | Đạt | P · Nhân viên chỉ vào cổng đúng bãi. |
| TC-003-2 | 1 | [AC-02 · Đăng nhập đúng phạm vi](003-access-control/spec.md) | Đạt | P · Khóa làm phiên hiện tại mất quyền. |
| TC-003-3 | 1 | [AC-03 · Đổi và cấp lại mật khẩu](003-access-control/spec.md) | Đạt | P · Không đổi vai trò qua hồ sơ. |
| TC-003-4 | 1 | [AC-04 · Đổi và cấp lại mật khẩu](003-access-control/spec.md) | Đạt | P · Cấp lại làm mất hiệu lực phiên cũ. |
| TC-004-1 | 2 | [AC-01 · Đăng ký và duyệt](004-lot-management/spec.md) | Đạt | G · Bãi thường 20 suất chờ duyệt bị ẩn. |
| TC-004-2 | 2 | [AC-02 · Đăng ký và duyệt](004-lot-management/spec.md) | Đạt | G · Không mở khóa từ trạng thái từ chối. |
| TC-004-3 | 2 | [AC-03 · Tạm khóa an toàn](004-lot-management/spec.md) | Đạt | G · Chặn OTP đang dở, xe đã trả vẫn ra. |
| TC-004-4 | 2 | [AC-04 · Tạm khóa an toàn](004-lot-management/spec.md) | Đạt | G · Nhân viên xử lý hai suất và chặn xe mới. |
| TC-005-1 | 2 | [AC-01 · Phân công](005-staff-shifts/spec.md) | Đạt | G · Đổi bãi vô hiệu biểu mẫu cũ, giữ nguyên lượt. |
| TC-005-2 | 2 | [AC-02 · Phân công](005-staff-shifts/spec.md) | Đạt | G · Chặn sai chủ, vượt hạn mức và phiên cũ. |
| TC-005-3 | 2 | [AC-03 · Bàn giao giữa các ca](005-staff-shifts/spec.md) | Đạt | GĐ B · Nhập xe qua cổng thử, đặt giờ vào 21 giờ 59, kiểm tra đúng xe ở mốc 22 giờ trên Edge và một lượt trong SQL. |
| TC-005-4 | 2 | [AC-04 · Bàn giao giữa các ca](005-staff-shifts/spec.md) | Đạt | R · 05 giờ 59 thuộc ca đêm, 06 giờ sang ca sáng. |
| TC-006-1 | 4 | [AC-01 · Đọc và xác nhận](006-gate-ocr/spec.md) | Một phần | GĐ B · Đọc đúng 30/30 ảnh chữ tổng hợp trước khi sửa tay. Chưa đo trên ảnh xe thật. |
| TC-006-2 | 4 | [AC-02 · Đọc và xác nhận](006-gate-ocr/spec.md) | Một phần | GĐ B · Không điền biển ở cả 10 mẫu âm tổng hợp. Chưa đo trên cảnh thật. |
| TC-006-3 | 4 | [AC-03 · Nhận và trả xe](006-gate-ocr/spec.md) | Đạt | P+M · Mã sai bãi bị chặn, tranh lượt chỉ ghi một lần. |
| TC-006-4 | 4 | [AC-04 · Nhận và trả xe](006-gate-ocr/spec.md) | Đạt | M · Thiếu phí bị chặn, trả đủ giải phóng đúng một ô. |
| TC-007-1 | 4 | [AC-01 · Dẫn đường khi tới bãi](007-indoor-map/spec.md) | Đạt | UI+M · Tra cứu OTP đúng ID ô. Edge hiển thị tuyến ô đã gán trên dữ liệu mẫu. |
| TC-007-2 | 4 | [AC-02 · Dẫn đường khi tới bãi](007-indoor-map/spec.md) | Đạt | M · Loại ô cô lập, kiểm tra dốc và chặn sơ đồ bãi thường. |
| TC-007-3 | 4 | [AC-03 · Đổi ô và bảo trì](007-indoor-map/spec.md) | Đạt | M · Đổi ô tiếp cận được không đổi sức chứa. |
| TC-007-4 | 4 | [AC-04 · Đổi ô và bảo trì](007-indoor-map/spec.md) | Đạt | M · Tranh ô chỉ một xe thắng. Chặn sửa tay trạng thái. |
| TC-008-1 | 3 | [AC-01 · Xem phí minh bạch](008-fees-payments/spec.md) | Đạt | G+R · Đạt biên 15, 65, 75 phút và vượt 75 phút một giây. |
| TC-008-2 | 3 | [AC-02 · Xem phí minh bạch](008-fees-payments/spec.md) | Đạt | G+R · Đạt trần theo 24 giờ và giữ giá lúc vào. |
| TC-008-3 | 3 | [AC-03 · Thanh toán mô phỏng và đối soát](008-fees-payments/spec.md) | Đạt | G · Báo giá hết hạn trả 409, xác nhận lặp chỉ thu một lần. |
| TC-008-4 | 3 | [AC-04 · Thanh toán mô phỏng và đối soát](008-fees-payments/spec.md) | Đạt | G · Phát hiện chênh 25.000đ. |
| TC-009-1 | 3 | [AC-01 · Xem hoạt động bãi](009-reporting/spec.md) | Đạt | G+R · 14 trong bãi, 3 còn nhận theo Rules, báo cáo đối chiếu với SQL mẫu. |
| TC-009-2 | 3 | [AC-02 · Xem hoạt động bãi](009-reporting/spec.md) | Đạt | G · Chặn báo cáo khác chủ. |
| TC-009-3 | 3 | [AC-03 · Doanh thu đúng kỳ](009-reporting/spec.md) | Đạt | G · Hai khoản tách theo ngày thu. |
| TC-009-4 | 3 | [AC-04 · Doanh thu đúng kỳ](009-reporting/spec.md) | Đạt | G · Tổng hợp đủ 25 giao dịch trước phân trang. |
| TC-010-1 | 3 | [AC-01 · Xem và gia hạn](010-service-plans/spec.md) | Đạt | G · Gia hạn hai tháng đến 15/05, gửi lặp không nhân đôi. |
| TC-010-2 | 3 | [AC-02 · Xem và gia hạn](010-service-plans/spec.md) | Đạt | G · Chặn xác nhận giá cũ. |
| TC-010-3 | 3 | [AC-03 · Đối soát gói](010-service-plans/spec.md) | Đạt | G · Điều chỉnh 0đ có lịch sử. |
| TC-010-4 | 3 | [AC-04 · Đối soát gói](010-service-plans/spec.md) | Đạt | G · Đánh dấu số dư đầu kỳ và chênh lệch. |
| TC-011-1 | 1 | [AC-01 · Quản trị đúng đối tượng](011-admin-audit/spec.md) | Đạt | P · Chặn tự khóa và sai bãi. |
| TC-011-2 | 1 | [AC-02 · Quản trị đúng đối tượng](011-admin-audit/spec.md) | Đạt | P · Thu hồi phiên và ghi sự kiện một lần. |
| TC-011-3 | 1 | [AC-03 · Truy vết](011-admin-audit/spec.md) | Đạt | P · Giá trước và sau có nhật ký theo phạm vi. |
| TC-011-4 | 1 | [AC-04 · Truy vết](011-admin-audit/spec.md) | Đạt | P · Hoàn tác khi lỗi và kiểm tra che dữ liệu. |
| TC-012-1 | 2 | [AC-01 · Bãi tạm khóa và khách đã đến](012-exceptions/spec.md) | Đạt | G · Xử lý suất khi khóa có lý do, không giải phóng hai lần. |
| TC-012-2 | 2 | [AC-02 · Bãi tạm khóa và khách đã đến](012-exceptions/spec.md) | Đạt | G · Giữ suất đã đến, xử lý đồng thời chỉ một kết quả. |
| TC-012-3 | 2 | [AC-03 · Mâu thuẫn và mất kết nối](012-exceptions/spec.md) | Đạt | G · Tác vụ tự gắn cờ xe 30 giờ. Xe vẫn PARKING, thu tiền rồi ra thành công. |
| TC-012-4 | 2 | [AC-04 · Mâu thuẫn và mất kết nối](012-exceptions/spec.md) | Đạt | G+M · Thử lại sau khi ghi cho đúng kết quả, đối soát được. |
| E01 | 4 | Khách giữ B, OTP, đến cổng, OCR, xác nhận, đổi B1 sang A2, xem đường, trả phí, ra. | Đạt | GĐ B · Edge chạy toàn bộ trên cùng lượt, ảnh tổng hợp qua OCR, đổi giữa hai ô tương đương, đúng đường 2D, giao dịch và xe ra. |
| E02 | 3 | Vãng lai vào A, không có ô, ở 65 phút, trả mô phỏng, ra. | Đạt | G · Vãng lai 65 phút thu 25.000đ một lần, xe ra. |
| E03 | 2 | Khóa bãi khi đang có HELD, ARRIVED, PARKING và PAID. Một khách đang nhập OTP. | Đạt | G · Khóa bãi chặn khách mới, xử lý suất và cho xe ra. |
| E04 | 3 | Trả tiền qua nửa đêm, gửi lại xác nhận và gia hạn gói cùng ngày. | Đạt | G · Tách ngày thu, gia hạn và đối soát không ghi trùng. |
| E05 | 4 | Mất mạng sau ghi, tải lại, thay đổi quyền và thử thao tác từ trang cũ. | Đạt | GĐ B · Ngắt phản hồi sau khi SQL ghi, tải lại, OTP khôi phục đúng hạn, từ chối form cũ sau khóa quyền, hủy một lần. |
