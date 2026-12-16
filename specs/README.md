# SmartParking · Hồ sơ đồ án

[Luồng không vé và kết quả kiểm thử](ticketless.md) · [Quyết định D05](decisions.md)


Cập nhật 16/12/2026 · [Nguyên tắc](../.specify/memory/constitution.md) · [Quyết định nghiệp vụ](decisions.md) · [Cách chạy dự án](../README.md)

[Báo cáo bản demo](release-check.md) · [53 ca nghiệm thu](acceptance-register.md) · [Mẫu khảo sát thực địa](field-check.md)

[Giai đoạn B · Đánh giá và tích hợp](phase-b.md) · [Giai đoạn A · 16/12/2026](phase-a.md) · [Rà soát trước khi sửa](bao-cao-tong-the-ef5e22f.md)

## Bắt đầu từ đâu

| Nhu cầu | Tài liệu |
|---|---|
| Theo dõi tiến độ | [Báo cáo giai đoạn 2 & 3](phase-2-3-report.md) · [Giai đoạn 1](phase-1-report.md) · [Kế hoạch hoàn thiện 6 giai đoạn](completion-plan.md) · [Bảng nghiệm thu 53 ca](acceptance-register.md) |
| Hiểu hệ thống và thứ tự triển khai | [Kiến trúc và lộ trình](architecture.md) |
| Đọc cấu trúc SQL Server | [Sơ đồ ERD và từ điển 169 cột](database.md) |
| Xem vai trò và quyền | [Sơ đồ Use Case và ma trận quyền](permissions.md) |
| Đối chiếu các bước từ đặt đến trả xe | [Quy trình và chuyển trạng thái](workflows.md) |
| Thiết kế màn hình | [Quy chuẩn giao diện](ui.md) |
| Nghiệm thu | [48 ca theo tính năng và 5 kịch bản xuyên suốt](testing.md) |
| Xem lại đợt 001–002 | [Kế hoạch cũ](plan.md) · [Kết quả và công việc còn lại](tasks.md) |

001–002 đã có bản demo. 003 và 011 đã qua [kiểm thử giai đoạn 1](phase-1-report.md). 004, 005, 007, 008, 009, 010 và 012 (cùng 001-T008, 002-T006/T011 và 006-T001/T003/T004 — tổng 55/59 task) đã hoàn tất và qua [kiểm thử giai đoạn 2–4](phase-2-3-report.md). Chỉ còn 4 task khảo sát tọa độ GPS thực địa và đo bộ ảnh biển thực / webcam thật (001-T003, 002-T002, 002-T010, 006-T002). Chỉ coi một chức năng đã đạt khi có bằng chứng kiểm thử. Khi đọc tài liệu cũ, áp dụng quyết định mới nhất trong [sổ quyết định](decisions.md) cho thiết kế đích.

## Dùng GitHub Spec Kit với Codex

Mở thư mục SmartParking làm thư mục dự án trong Codex. Phiên bản khởi tạo là Specify CLI 1.5.0 với 9 kỹ năng trong `.agents/skills`, sử dụng script Python. Xem [nguyên tắc dự án](../.specify/memory/constitution.md).

| Tính năng | Tài liệu riêng |
|---|---|
| 001 · Tìm bãi và sức chứa | [Đặc tả](001-lot-availability/spec.md) · [Kế hoạch](001-lot-availability/plan.md) · [Task](001-lot-availability/tasks.md) |
| 002 · Giữ suất và tiếp nhận xe | [Đặc tả](002-nearby-reservation/spec.md) · [Kế hoạch](002-nearby-reservation/plan.md) · [Task](002-nearby-reservation/tasks.md) |
| 003 · Tài khoản và phân quyền | [Đặc tả](003-access-control/spec.md) · [Kế hoạch](003-access-control/plan.md) · [Task](003-access-control/tasks.md) |
| 004 · Đăng ký và quản lý bãi | [Đặc tả](004-lot-management/spec.md) · [Kế hoạch](004-lot-management/plan.md) · [Task](004-lot-management/tasks.md) |
| 005 · Nhân viên và ca trực | [Đặc tả](005-staff-shifts/spec.md) · [Kế hoạch](005-staff-shifts/plan.md) · [Task](005-staff-shifts/tasks.md) |
| 006 · Nhận diện ô tô và vận hành cổng | [Đặc tả](006-gate-ocr/spec.md) · [Kế hoạch](006-gate-ocr/plan.md) · [Task](006-gate-ocr/tasks.md) |
| 007 · Sơ đồ mô phỏng và quản lý ô | [Đặc tả](007-indoor-map/spec.md) · [Kế hoạch](007-indoor-map/plan.md) · [Task](007-indoor-map/tasks.md) |
| 008 · Tính phí và đối soát thu tiền | [Đặc tả](008-fees-payments/spec.md) · [Kế hoạch](008-fees-payments/plan.md) · [Task](008-fees-payments/tasks.md) |
| 009 · Dashboard và báo cáo doanh thu | [Đặc tả](009-reporting/spec.md) · [Kế hoạch](009-reporting/plan.md) · [Task](009-reporting/tasks.md) |
| 010 · Gói dịch vụ và gia hạn mô phỏng | [Đặc tả](010-service-plans/spec.md) · [Kế hoạch](010-service-plans/plan.md) · [Task](010-service-plans/tasks.md) |
| 011 · Quản trị và nhật ký hệ thống | [Đặc tả](011-admin-audit/spec.md) · [Kế hoạch](011-admin-audit/plan.md) · [Task](011-admin-audit/tasks.md) |
| 012 · Ngoại lệ và sự cố vận hành | [Đặc tả](012-exceptions/spec.md) · [Kế hoạch](012-exceptions/plan.md) · [Task](012-exceptions/tasks.md) |

Khi lập hồ sơ này, máy đang chọn 002 qua `.specify/feature.json`. Tệp này chỉ dùng tại máy. Khi đổi tính năng, kiểm tra đường dẫn trước khi lập kế hoạch hoặc triển khai. Trong PowerShell, chạy từ thư mục SmartParking để kiểm tra tạm một tính năng. Đặt SPECIFY_FEATURE_NO_PERSIST như bên dưới để tránh ghi đè lựa chọn hiện hành.

```powershell
specify --version
specify integration list
# Ví dụ kiểm tra riêng 008
$env:SPECIFY_FEATURE_NO_PERSIST = "1"
$env:SPECIFY_FEATURE_DIRECTORY = "specs/008-fees-payments"
python .specify/scripts/python/check_prerequisites.py --json --require-spec --require-tasks --include-tasks
# Kết thúc làm việc với 008 và trở lại lựa chọn mặc định
Remove-Item Env:SPECIFY_FEATURE_DIRECTORY
Remove-Item Env:SPECIFY_FEATURE_NO_PERSIST
```

Trong Codex, dùng `$speckit-analyze` để rà soát đặc tả, kế hoạch và task của tính năng hiện tại. Với tính năng mới, bắt đầu bằng `$speckit-specify`, làm rõ bằng `$speckit-clarify` khi cần, sau đó dùng `$speckit-plan`, `$speckit-tasks`, `$speckit-analyze` và `$speckit-implement`. Dùng `$speckit-checklist` để rà yêu cầu, `$speckit-converge` để đối chiếu kết quả và `$speckit-constitution` khi cần thay đổi nguyên tắc chung.

## Quyết định đã thống nhất

- Quản lý nhiều bãi đỗ trên cùng bản đồ. Khách tìm kiếm, xem thông tin, đặt chỗ và sử dụng sơ đồ mô phỏng tại bãi có hỗ trợ.
- Khách không cần tài khoản. Xác minh số điện thoại bằng OTP khi giữ chỗ hoặc tìm lại mã. OTP được mô phỏng trong bản demo, có thể thay bằng dịch vụ SMS sau này. Áp dụng [D05](decisions.md) cho tra phí bằng biển, số điện thoại và OTP.
- Chỉ phục vụ ô tô trong phạm vi đồ án. Gợi ý bãi gần và thời hạn giữ chỗ linh hoạt theo hành trình đến cổng. Khách giữ một suất tại bãi, hệ thống gợi ý ô trống khi xe đến bãi có sơ đồ.
- Bãi thường quản lý theo tổng lượt vào và ra. Bãi có sơ đồ quản lý từng vị trí, đối chiếu với lượt gửi.
- Ưu tiên demo nhận diện biển số thật bằng ảnh hoặc webcam máy tính. Mô phỏng không gian bãi và nhận diện biển số là hai chức năng riêng.
- Phát triển tiếp trên SmartParking_Local. Chỉ thay đổi dữ liệu theo nghiệp vụ đã chốt. Không nhập hay chỉnh sửa SmartParking_Dev và SmartParkingDB.

## Kịch bản bảo vệ đồ án đề xuất

1. Khách tìm các bãi gần một điểm đến, so sánh giá và số chỗ có thể nhận thêm. Chọn một bãi và đặt chỗ.
2. Khách nhập biển ô tô và số điện thoại, xác minh OTP mô phỏng, nhận mã đặt chỗ và hạn đến cổng. Khi xe đến, nhân viên chọn đúng bãi và cho webcam đọc biển. Nếu biển số không khớp, nhân viên kiểm tra trước khi tiếp nhận.
3. Nhân viên xác nhận xe qua cổng. Hệ thống chuyển chỗ đã giữ thành lượt gửi, không trừ sức chứa hai lần. Khách vãng lai được để trống SĐT.
4. Tại bãi có sơ đồ, khách xem tuyến đường mô phỏng đến ô được chỉ định. Khi vị trí thực tế khác dự kiến, nhân viên ghi nhận thay đổi để các màn hình thống nhất.
5. Khách xem phí bằng biển, SĐT và OTP hoặc nhờ nhân viên tại cổng, thực hiện thanh toán theo phương thức đã chọn cho bản demo. Nhân viên kiểm tra xe ra. Khi xác nhận xe đã rời bãi, hệ thống trả lại đúng một chỗ.
6. Chủ bãi đối chiếu số xe, lượt gửi và khoản thu. Lặp lại kịch bản với bãi thường để chứng minh hệ thống hoạt động khi không có sơ đồ.

## Thử nghiệm nhận diện

**Nên thử webcam ngay trong lúc chuẩn bị phần 001.** Dùng bộ ảnh được phép sử dụng với đáp án đã biết, thử ánh sáng khác nhau và ảnh không có biển. Đo tỷ lệ đúng toàn biển, số lần đọc sai, số lần không đọc được và thời gian xử lý. Thử cùng ảnh ở đầu vào tệp và qua webcam. Không dùng biển số ngẫu nhiên hoặc độ tin cậy ghi sẵn làm kết quả nhận diện. Chưa cần nối thử nghiệm này với dữ liệu xe thật.

## Các ranh giới nghiệp vụ đề xuất

| Khái niệm | Ý nghĩa |
|---|---|
| Bản đồ công khai | Cho biết vị trí, giờ mở, mức giá và sức chứa. Không hiện biển số, mã lượt hoặc vị trí cụ thể của xe cá nhân. |
| Đặt chỗ | Cam kết giữ một suất theo thời hạn. Khách chưa qua cổng nên chưa được tính là xe trong bãi. |
| Lượt gửi | Bắt đầu khi xác nhận xe vào. Xe đã thanh toán nhưng chưa ra vẫn chiếm chỗ. |
| Mã riêng / QR | QR là cách biểu diễn mã. Cần phân biệt quyền xem đặt chỗ, xem lượt gửi và xác nhận thu tiền. |
| Biển số đọc từ ảnh | Dữ liệu hỗ trợ nhân viên đối chiếu. Có thể đọc sai, không tự cấp quyền truy cập thông tin của khách. |
| Trạng thái ô | Đối chiếu với lượt gửi. Khi chưa khớp thì báo cần kiểm tra, không tự xóa lượt hoặc tự giải phóng ô. |

## Quyết định ảnh hưởng nhiều tính năng

- D01 · Lượt mới trừ thời gian miễn ở đầu lượt trước khi làm tròn. Lượt cũ giữ phiên bản tính phí cũ.
- D02 · Đã chốt thanh toán và gia hạn mô phỏng có đối soát riêng.
- D03 · Đã chốt tạm khóa dừng nhận mới, vẫn cho xe ra và để nhân viên giải quyết suất giữ.
- D04 · Ngưỡng đặt gần bãi và phạm vi demo. Xem [quy tắc cùng các câu hỏi còn mở](decisions.md).
