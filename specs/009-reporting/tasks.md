# 009 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Xem hoạt động bãi

- [x] T001 [US1] Dùng Services/Availability.cs và bổ sung dịch vụ tổng hợp dùng chung cho Controllers/OwnerController.cs và Controllers/AdminController.cs. (FR-01)
- [x] T002 [US1] So sánh kết quả lọc theo bãi, toàn chủ, toàn hệ thống và quyền nhân viên. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 009.

## US2 · Doanh thu đúng kỳ

- [x] T003 [US2] Đổi truy vấn tiền ở Controllers/OwnerController.cs, Controllers/AdminController.cs và Controllers/StaffController.cs, liên kết danh sách trong Views/Owner/Billing.cshtml. (FR-02)
- [x] T004 [US2] Dựng giao dịch qua mốc ngày, ca trực và phân trang, so số tiền theo mã giao dịch với báo cáo. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 009.

<a id="b02"></a>

## Sprint 8 · B02 · 17/12/2026

[Issue #19](https://github.com/hodong440-droid/smart-parking-management/issues/19) · [Mã và kiểm thử 13ee8f3](https://github.com/hodong440-droid/smart-parking-management/commit/13ee8f38d2f9ee43443091d3816d885a203381d1) · Bổ sung ngoài 53 ca gốc.

- [x] T005 · Dùng chung bộ lọc bãi, biển hoặc mã xe và ngày. Phân biệt thời điểm vào, ngày thanh toán và thời điểm lập chứng từ.
- [x] T006 · Phân trang độc lập các sổ của chủ bãi, lịch sử nhân viên và sổ gia hạn của quản trị. Giữ điều kiện khi chuyển trang. Hiện khoảng dòng và tổng.
- [x] T007 · Kiểm tra SQL và điều hướng thực trên Edge với dữ liệu thử.

### Bằng chứng

Trên bản 20dff39, kiểm tra trang đầu thất bại vì không có phân trang lịch sử. Giới hạn cũ 40 lượt, 50 gia hạn, 100 lượt nhân viên và 15 chứng từ quản trị khiến các dòng cũ hơn không truy cập được từ danh sách.

Chạy [ledger.cjs](../../tests/Acceptance/ledger.cjs) trên localhost:5177 với SQL Express mới và seed demo mặc định. Đạt 6/6 nhóm. Dữ liệu giả lập cho ngày 02/10/2025 gồm 41 lượt vào và một xe vào lúc 23:55 ngày hôm trước, trả lúc 00:01. Mỗi khoản thu 10.000đ. Tạo 51 chứng từ gia hạn cùng thời điểm, mỗi chứng từ 20.000đ.

| Quan sát | Kết quả |
|---|---|
| Chủ bãi chuyển sang trang cuối | Lịch sử còn 1/41 dòng trên trang, phí xe 2/42 và gia hạn 11/51. Tổng phí 420.000đ và gia hạn 1.020.000đ trên cả ba trang. |
| Dùng mã xe, lọc biển khác, chọn sai bãi hoặc đảo khoảng ngày | Mã xe trả đúng 41 lượt. Biển khác trả 0 lượt và 0 giao dịch, vẫn đủ 51 gia hạn. Sai bãi hoặc khoảng ngày bị từ chối. |
| Nhân viên và quản trị | Lượt 101 vẫn xem được với trạng thái và biển đã chọn. Quản trị xem được chứng từ cũ nhất trong 51 chứng từ mẫu ở trang 4. |
| Edge 1440 × 844 và 390 × 844 | Lọc rồi bấm trang sau của ba bảng, mỗi bảng hiện 20 dòng ở trang 2, giữ bãi và biển số. Không tràn ngang toàn trang. |

Build Release không có lỗi hoặc cảnh báo. Đã chạy 99/99 kiểm tra quy tắc, 5/5 nhóm gia hạn, 24/24 kiểm tra Sprint 7 và hai bộ tích hợp giai đoạn 2–4 thành công. Tất cả database thử đã dọn sau khi chạy.

Số liệu dùng dữ liệu cố định trên SQL thử. Chưa đo hiệu năng nhiều bãi hay tải ghi đồng thời khi lật trang. Phần đo hiệu năng thuộc C01.

## Sprint 8 · C01 · 17/12/2026

[Issue #21](https://github.com/hodong440-droid/smart-parking-management/issues/21) · [Bảng đo và cách chạy](performance.md)

- [x] Đo 7 luồng trước và sau ở 3, 30 và 100 bãi giả lập. Ghi thời gian lấy khóa ứng dụng trong bài đo tuần tự.
- [x] Tổng hợp biểu đồ theo ngày, giảm lượng dữ liệu khi chọn bãi và đối chiếu sổ thu theo lượt.
- [x] Đối chiếu số suất, tổng lượt và tổng tiền. Release không cảnh báo, 101 kiểm tra quy tắc và 7 nhóm đối soát đạt. Các bộ tích hợp giai đoạn 2–4 đạt, gồm kiểm tra doanh thu qua nửa đêm và tranh suất. Edge đã kiểm tra 14 màn hình, không ghi nhận lỗi theo tiêu chí tự động.

Chưa có số liệu tải thật. Giữ khóa ghi hiện tại. Cần đo riêng tranh chấp khi nhiều cổng cùng nhận xe trước khi thay đổi phạm vi khóa.
