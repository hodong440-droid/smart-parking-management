# Giai đoạn 2, 3 & 4 (Phần mã nguồn) · Vận hành bãi, Ca trực, Sự cố, Giá D01, Hai sổ đối soát và Sơ đồ/Cổng

Ngày 15/12/2026 · [Kế hoạch](completion-plan.md) · [Quyết định nghiệp vụ](decisions.md) · [Bộ thử GĐ 2–3](../tests/PhaseTwoThree/verify-p2-p3.cjs) · [Bộ thử GĐ 4](../tests/PhaseFour/verify-p4.cjs)

Đã hoàn thành và kiểm chứng tự động toàn bộ **26 công việc của Giai đoạn 2 & 3** (`004`, `005`, `008`, `009`, `010`, `012`, `002-T006`, `002-T011`) cùng **8 công việc mã nguồn & đồng thời của Giai đoạn 4** (`001-T008`, `006-T001`, `006-T003`, `006-T004`, `007-T001..T004`). Tổng cộng **55/59 task** toàn dự án đã hoàn tất có bằng chứng.

- Biên dịch `.NET 10`: **0 lỗi, 0 cảnh báo**.
- Bộ kiểm thử quy tắc trong bộ nhớ [`tests/Rules`](../tests/Rules/Program.cs): **51/51 ca đạt** (tăng từ 22/32 ca trước đây, bổ sung ranh giới 3 khung ca `06:00` / `14:00` / `22:00`, 7/7 ví dụ chuẩn D01, khóa giá lúc vào, tương thích lượt cũ và kỳ gia hạn gói).
- Bộ kiểm thử tích hợp HTTP + SQL Server [`tests/PhaseTwoThree/verify-p2-p3.cjs`](../tests/PhaseTwoThree/verify-p2-p3.cjs): **Đạt toàn bộ** trên database thử hoàn toàn tách biệt (`SmartParking_Test_P23_DAE535B8`), tự động dọn sạch sau khi chạy.

## Kết quả kiểm thử theo đặc tả

| Nhóm ca | Kết quả đã xác minh trên SQL Express thử |
|---|---|
| `TC-004-1`, `TC-004-2` | Bãi thường 20 suất không sơ đồ tạo ở `PENDING`, ẩn khỏi `/Home/Capacity`. Trả hồ sơ lưu và hiển thị `StatusReason` ở `/Owner/Infrastructure`. Chặn duyệt thẳng hoặc dùng `SuspendLot` từ `REJECTED`; bắt buộc qua `ResubmitLot` (`REJECTED → PENDING → APPROVED`). |
| `TC-004-3`, `TC-004-4`, `TC-012-1`, `TC-012-2`, `E03` | `SuspendLot` dùng chung khóa giao dịch `SmartParking.capacity` với đặt chỗ và nhận xe. Khi khóa bãi: loại khỏi `/Home/Capacity` (trang khách đang mở cũng tự ẩn bãi), từ chối OTP đang dở và xe vãng lai vào mới, vẫn cho xe bên trong thanh toán và ra cổng. Tự mở sự cố `HOLD_SUSPENDED` và `ARRIVED_OVERDUE`. Chặn mở lại bãi khi còn sự cố/suất treo. Hai yêu cầu `ResolveIncident` đồng thời cùng `Version` chỉ 1 thành công (`200`), 1 bị từ chối (`409`), không hoàn trùng suất. |
| `TC-005-1` đến `TC-005-4` | `UpdateStaff` kiểm tra chủ sở hữu bãi đích, `MaxStaff` của gói đích và `SessionVersion` chống gửi từ trang cũ. Chuyển bãi thu hồi ngay phiên cũ và chặn form cũ qua `expectedLotId`, giữ nguyên lượt cũ tại bãi A. Bổ sung `ShiftSchedule` tách đúng `[06:00, 14:00)`, `[14:00, 22:00)`, `[22:00, 06:00)` không trùng tại `05:59` / `06:00` và bảng bàn giao xuyên ca trên `/Staff`. |
| `TC-012-3`, `TC-012-4` | Lượt quá `StaleSessionHours` gắn `NeedsReview` và mở `STALE_SESSION` trong `Incidents`, không tự đóng lượt, xe vẫn trả phí và ra bình thường. Bổ sung tra cứu đối chiếu theo biển số, mã đặt, `RequestId`, `PaymentRef` tại `/Staff`. |
| `TC-008-1` đến `TC-008-4`, `E02` | Lượt mới lưu `PricingVersion = 1` (D01) và bản chụp biểu giá lúc vào (`AppliedPricePerUnit`, `AppliedUnitMinutes`, `AppliedGraceMinutes`, `AppliedMaxDailyPrice`, `AppliedExitWindowMinutes`). Đạt 7/7 mốc D01 (65 phút và 75 phút = `25.000đ`, 75 phút 1 giây = `50.000đ`, 24h01p = `175.000đ`). Đổi giá bãi lên `40.000đ` không đổi phí lượt đã vào (`25.000đ`). Lượt cũ (`PricingVersion = 0`) giữ nguyên công thức cũ. Phát hiện chính xác khoản chênh `+25.000đ` và khoản lịch sử `+50.000đ` thiếu chứng từ trên `/Owner/Billing`. |
| `TC-009-1` đến `TC-009-4`, `E04` | `ReportingService` lọc phạm vi bãi trước khi tính tổng và phân trang, chặn chủ A đọc bãi chủ B (`TC-009-2`). Doanh thu ngày và ca tính từ `PaymentTransactions.PaidAt` (`COMPLETED`), tách khoản thiếu `PaidAt`. Khoản trả `25.000đ` trước nửa đêm và `10.000đ` sau nửa đêm nằm đúng 2 ngày. Với 25 giao dịch cùng ngày, tổng báo đủ 25 giao dịch (`130.000đ`) dù trang 1 hiển thị 20 dòng, tách hoàn toàn khỏi tiền gia hạn gói. |
| `TC-010-1` đến `TC-010-4` | Sổ `ServiceRenewals` lưu `RequestId` duy nhất chống bấm đúp (`15/03/2027` + 2 kỳ tháng → `15/05/2027`, gửi lặp giữ nguyên hạn và 1 chứng từ). Chặn gói bị ẩn hoặc giá thay đổi (`expectedUnitPrice`). Điều chỉnh quản trị (`ADMIN_ADJUST`) bắt buộc lý do, ghi `0đ` doanh thu. Gắn nhãn `OPENING_BALANCE` cho gói đầu kỳ chưa có sổ và `MISMATCH` khi hạn lệch chứng từ cuối. |
| `011` & `007-T001..T004` | `AuditEvents` ghi đủ `Lot.Create`, `Lot.Status`, `User.Assign`, `Incident.Open`, `Incident.Resolve`, `Hold.Release`, `Plan.Renew`, `Plan.Adjust`, `Session.Slot` và không chứa mật khẩu, email hay SĐT. Trang `IndoorMap` khởi tạo lưới và tuyến 2D độc lập với WebGL, không vẽ tuyến đi xuyên qua ô đỗ khác. Hai xe tranh cùng một ô hoặc nhân viên đổi ô đồng thời với chủ bãi bật bảo trì chỉ 1 thao tác thành công (`302`), 1 bị từ chối (`409`). |
| `001-T008`, `006-T001/3/4`, `E01`, `E05` | Khởi động lại máy chủ 2 lần liên tiếp giữ nguyên số bãi, ô, tài khoản và gói. Nhập lại lưới JSON lỗi không ghi đè bản đồ đang chạy. Đồng bộ đọc mã QR 32 ký tự không gạch nối và lý do sửa OCR giữa `/api/gate/*` và `StaffController`. Chặn xe đã trả phí nhưng quá `ExitWindowMinutes` có phát sinh đơn vị D01 mới cho đến khi thu đủ chênh lệch. Hoàn tất trọn vẹn các luồng xuyên suốt `E01` đến `E05` trên dữ liệu thử. |

## Cập nhật `SmartParking_Local` và sao lưu

- Đã sao lưu `COPY_ONLY` kèm `CHECKSUM` và xác minh `RESTORE VERIFYONLY` thành công tại `SmartParking_Local_before_P23_CA2D03C5.bak` trong thư mục Backup mặc định của `.\SQLEXPRESS`.
- Áp dụng 2 migration mới: [`20261215110115_PhaseTwoOperationsIncidents.cs`](../Migrations/20261215110115_PhaseTwoOperationsIncidents.cs) và [`20261215141638_PhaseThreePricingReconciliation.cs`](../Migrations/20261215141638_PhaseThreePricingReconciliation.cs) (nâng tổng số migration từ `12` lên `14`).
- Đối chiếu trước và sau trên `SmartParking_Local`: giữ nguyên `7` tài khoản, `3` bãi, `4` lượt gửi (`LegacySessions = 4`, tổng `AmountPaid = 50.000đ`), `518` ô bản đồ, `12` thiết bị, `3` gói dịch vụ, `4` xe, `0` đặt chỗ, `0` giao dịch, `0` sự cố, `0` chứng từ gia hạn. Không chạm tới `SmartParking_Dev` hay `SmartParkingDB`.

## Phần còn mở (Thực địa & Diễn tập bàn giao)

- **Thực địa & Thiết bị vật lý (4/59 task còn mở)**:
  - `001-T003` & `002-T002`: Khảo sát, xác minh tọa độ GPS thực tế của từng cổng ngoài hiện trường trước khi bỏ cờ `DemoLocation`.
  - `002-T010` & `006-T002`: Đo tỷ lệ nhận diện đúng toàn biển, đọc sai, bỏ sót và thời gian trung vị trên webcam thật và bộ ≥ 30 ảnh biển thực tế (1 dòng, 2 dòng, thiếu sáng) + 10 ảnh âm tính.
- **Giao diện & Nghiệm thu tổng thể (Giai đoạn 5–6)**: Rà soát trực quan responsive `390 / 768 / 1360 px`, điều hướng bàn phím và điền biên bản 53 ca trên phiên bản ứng viên cuối tại [`acceptance-register.md`](acceptance-register.md).
