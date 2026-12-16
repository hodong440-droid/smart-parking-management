# SmartParking · Hồ sơ kỹ thuật

[Chạy dự án](../HUONG_DAN.md) · [Kế hoạch](../PROJECT_PLAN.md) · [Nguyên tắc](../.specify/memory/constitution.md) · [Quyết định nghiệp vụ](decisions.md)

[Kế hoạch mở rộng M1–M3](../PROJECT_PLAN.md#mo-rong) · So sánh bãi và lịch sử xe, điều hành thời gian thực, mô phỏng nhiều bãi. Đây là phạm vi dự kiến triển khai.

## Thiết kế và kiểm thử

| Nội dung | Tài liệu |
|---|---|
| Kiến trúc | [Thành phần](architecture.md) · [ERD và từ điển dữ liệu](database.md) · [Quyền](permissions.md) |
| Nghiệp vụ | [Quy trình](workflows.md) · [Gửi xe không vé](ticketless.md) · [Giao diện](ui.md) |
| Nghiệm thu | [Kịch bản](testing.md) · [Kết quả 53 ca](acceptance-register.md) · [Khảo sát thực địa](field-check.md) |
| Bằng chứng theo đợt | [Giai đoạn 1](phase-1-report.md) · [Giai đoạn 2–4](phase-2-3-report.md) · [Demo](release-check.md) · [Đợt A](phase-a.md) · [Đợt B](phase-b.md) |

## Đặc tả theo tính năng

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

[Hồ sơ trước khi hợp nhất, gồm nhật ký kiểm thử 001–002 và kế hoạch cũ](https://github.com/hodong440-droid/smart-parking-management/tree/60179f6e55e26a7105a33986cc3024e69a744d90/specs)
