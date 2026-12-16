# 012 · Công việc và kiểm chứng

[Đặc tả](spec.md) · [Kế hoạch](plan.md) · [Bằng chứng kiểm thử giai đoạn 2 & 3](../phase-2-3-report.md)

## US1 · Bãi tạm khóa và khách đã đến

- [x] T001 [US1] Bổ sung thao tác giải quyết theo bãi trong Services/ParkingOperations.cs và Views/Staff/_Gate.cshtml, ghi lịch sử 011. (FR-01)
- [x] T002 [US1] Khóa khi có HELD, ARRIVED, PARKING và PAID, thử xử lý lặp và kiểm tra điều kiện ra. Ghi kết quả AC-01 và AC-02 trong hồ sơ kiểm thử của 012.

## US2 · Mâu thuẫn và mất kết nối

- [x] T003 [US2] Kiểm tra Services/StaleSessionCleanupService.cs, Controllers/BookingController.cs và Services/RuleFilter.cs, bổ sung màn hình đối chiếu giao dịch. (FR-02)
- [x] T004 [US2] Mô phỏng mất phản hồi sau commit và hai nhân viên xử lý cùng trường hợp. Kiểm tra số giao dịch và ô trước sau. Ghi kết quả AC-03 và AC-04 trong hồ sơ kiểm thử của 012.

## Sprint 7 · A01

- [x] Chặn nhận thông thường từ đúng hạn ARRIVED và khi có sự cố đang mở. Nhân viên chuyển cấp thì chỉ chủ bãi tương ứng được kết luận. Chủ xác nhận nhận xe khi bãi đang mở, thời gian tính từ lúc xác nhận. Nếu xe chưa vào, trả suất. Với lượt đã tồn tại, chỉ đối chiếu đóng sự cố. [Kết quả #12](../phase-b.md#sprint-7).
