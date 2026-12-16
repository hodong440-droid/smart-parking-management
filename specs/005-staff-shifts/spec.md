# 005 · Nhân viên và ca trực

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Chủ bãi phân công nhân viên, chuyển bãi và theo dõi trách nhiệm tại cổng.

## Hiện trạng đã đối chiếu

Chuyển nhân viên kiểm tra chủ bãi, hạn mức và phiên đăng nhập. Bàn giao theo ca 06–14, 14–22 và 22–06 hôm sau. Nhãn ca chưa chứng minh giờ thực trực.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Phân công · P1

Chủ bãi A và B cần chuyển một nhân viên giữa hai bãi mình quản lý.

- **FR-01** · Kiểm tra quyền sở hữu, email duy nhất và giới hạn nhân viên đích khi tạo hoặc chuyển.
- **AC-01** · Chuyển A sang B thành công thì yêu cầu tiếp theo ở A không ghi được, lượt cũ vẫn thuộc A.
- **AC-02** · Chuyển sang bãi khác chủ hoặc đã đầy hạn mức bị từ chối, giữ nguyên phân công.

### US2 · Bàn giao giữa các ca · P2

Nhân viên ca sau cần tiếp tục xử lý các xe và suất đến trước khi đổi ca.

- **FR-02** · Danh sách bàn giao gồm xe chưa ra, suất đã đến và ngoại lệ theo bãi.
- **AC-03** · Xe vào 21 giờ 59 vẫn hiển thị lúc 22 giờ và không tạo lượt mới.
- **AC-04** · Giao dịch lúc 05 giờ 59 nằm ở ca đêm. Đúng 06 giờ chuyển sang ca sáng, không cộng hai lần.

## Ngoại lệ

Khi đổi ca trong lúc có xe đến, giữ nguyên trạng thái ARRIVED và đọc lại quyền hiện tại trước khi ghi.

## Tiêu chí thành công

**SC-01** · Không có thao tác liên bãi sau chuyển và mỗi thời điểm chỉ thuộc một khung ca.

## Quyết định và giới hạn

Đề xuất ca dùng cho phân công và báo cáo. Chưa áp dụng khóa đăng nhập ngoài giờ, chấm công hay tính lương.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).

## Bổ sung ngày 16/12/2026

Nhân viên xem ba mốc giao ca gần nhất của bãi mình. Xe vào trước mốc, chưa ra hoặc ra sau mốc được tính bàn giao, kể cả đã trả phí còn trong bãi. Xe ra đúng mốc được loại. Dựng lại từ giờ vào và ra, không ghi thêm lượt. Xem [kết quả và giới hạn giai đoạn B](../phase-b.md).
