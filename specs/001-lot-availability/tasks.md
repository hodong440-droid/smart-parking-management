# 001 · Công việc theo đặc tả

## US1 · Tìm bãi

- [x] T001 [US1] Lưu tọa độ cổng và chế độ bãi trong Models/Entities.cs và Migrations/20261215035415_NearbyReservations.cs.
- [x] T002 [US1] Đồng bộ tìm kiếm, bản đồ và số suất trong Controllers/HomeController.cs và wwwroot/js/parking.js theo AC-01 đến AC-03.
- [ ] T003 [US1] Xác minh tọa độ cổng thực tế và kiểm thử từ chối GPS trên Views/Home/Map.cshtml.

## US2 · Bãi thường

- [x] T004 [US2] Khai báo và kiểm tra sức chứa trong Controllers/OwnerController.cs và Views/Owner/Infrastructure.cshtml.
- [x] T005 [US2] Kiểm tra xe chờ ra và suất giữ trong Services/Availability.cs và tests/Rules/Program.cs theo AC-04 đến AC-06.

## US3 · Bãi có sơ đồ

- [x] T006 [US3] Tính ô tiếp cận được, đối chiếu lượt và loại ô bảo trì trong Services/Availability.cs theo AC-07 và AC-08.
- [x] T007 [US3] Kiểm tra nhập sơ đồ và giới hạn thao tác từng bãi trong Controllers/OwnerController.cs và Controllers/StaffController.cs theo AC-09 và AC-10.
- [x] T008 [US3] Bổ sung kiểm thử tích hợp liên bãi, nhập lại lưới lỗi và khởi động lại hai lần trên dữ liệu thử trong tests/. (Xem [báo cáo giai đoạn 2–4](../phase-2-3-report.md))

## Giao diện công khai · 15/12/2026

Đã kiểm tra trang chủ, giới thiệu, bảng giá và bản đồ trên Edge ở 320, 390, 768, 960, 1120 và 1440 px. Có thử chuyển chế độ 414 px, menu, liên hệ, tìm kiếm, cửa sổ đặt chỗ và tra phí. Không dùng GPS thật. Xem [kiểm thử](../../tests/Acceptance/home.cjs) và [nguồn ảnh](../photo-credits.md).

## Bổ sung ngày 16/12/2026

Phân biệt cổng mẫu và cổng đã khảo sát. Đo sai số cổng vào và ra riêng bằng tọa độ tham chiếu có mã sự kiện. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
