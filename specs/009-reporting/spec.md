# 009 · Dashboard và báo cáo doanh thu

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Chủ bãi xem chỉ số từng bãi và toàn bộ bãi mình sở hữu. Quản trị viên xem tổng hợp hệ thống.

## Hiện trạng đã đối chiếu

Báo cáo tổng hợp PaymentTransactions đã hoàn tất theo ngày thu và phạm vi bãi, trước phân trang. Đối chiếu riêng phí xe, chênh lệch và tiền gói.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Xem hoạt động bãi · P1

Chủ bãi cần nhìn đúng lượng xe tại thời điểm xem, phân biệt xe trong bãi với số lượt đã tiếp nhận.

- **FR-01** · Tách xe đang gửi, đã trả chưa ra, suất giữ và suất còn nhận.
- **AC-01** · Bãi thường 20 chỗ có 12 PARKING, 2 PAID, 3 suất giữ. Báo cáo hiện 14 xe trong bãi và 3 suất có thể nhận.
- **AC-02** · Chủ sở hữu A truy vấn bãi của B không nhận tổng, chi tiết hoặc tên khách của B.

### US2 · Doanh thu đúng kỳ · P1

Người đối soát cần truy từ một tổng tiền đến từng giao dịch tạo thành số đó.

- **FR-02** · Chỉ tính giao dịch thành công theo thời điểm trả. Tách giao dịch thiếu chứng từ, chưa trả và thất bại.
- **AC-03** · Một xe trả 25.000đ trước nửa đêm và 10.000đ sau nửa đêm thì hai ngày lần lượt ghi 25.000đ và 10.000đ.
- **AC-04** · Có 25 giao dịch hoàn tất cùng ngày thì tổng gồm đủ 25 dù trang đầu chỉ hiện 20. Gia hạn gói không góp vào tổng phí xe.

## Ngoại lệ

Kỳ rỗng hiển thị 0 và điều kiện lọc. Giao dịch COMPLETED thiếu ngày trả phải được tách ra để kiểm tra. Không âm thầm gán vào ngày hiện tại.

## Tiêu chí thành công

**SC-01** · Tổng các bãi cùng phạm vi, cùng kỳ và cùng nguồn khớp tổng chi tiết đến đồng. Không trùng khoản thu giữa các ca.

## Quyết định và giới hạn

Báo cáo phục vụ đối soát mô phỏng. Xuất bảng tính và chia sẻ ra bên ngoài chưa được chốt.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).

## Giai đoạn A · 16/12/2026

Kiểm tra hai bộ dữ liệu biệt lập gồm chứng từ khớp và ngoại lệ lịch sử. Xem [A4](../phase-a.md).

## Sprint 8 · B02 · Tra cứu và phân trang

- **AC-05** · Chủ bãi chọn bãi, ngày đầu, ngày cuối và biển số hoặc mã xe trong một lần lọc. Lịch sử xe dựa vào ngày vào. Phí gửi dựa vào ngày trả của từng giao dịch thành công. Sổ gia hạn theo ngày lập chứng từ, độc lập với xe. Chọn lại bộ lọc về trang đầu. Chuyển trang trong một bảng giữ nguyên hai bảng còn lại.
- **AC-06** · Hiển thị số dòng đang xem trên tổng số dòng cùng điều kiện. Tổng tiền tính trên toàn kỳ. Với 41 lượt, 42 khoản thu và 51 gia hạn thì trang 3 của từng bảng lần lượt có 1, 2 và 11 dòng. Hai khoản thu cùng thời điểm vẫn sắp xếp ổn định.
- **AC-07** · Nhân viên được phép tra lượt thứ 101 của bãi đang làm việc, giữ bộ lọc trạng thái và từ khóa. Quản trị xem được chứng từ gia hạn sau 15 dòng đầu trong phạm vi bãi đã lọc.
- **AC-08** · Khi không có lượt xe phù hợp, lịch sử và giao dịch báo không có dữ liệu. Chứng từ gói vẫn hiển thị nếu thỏa bãi và thời gian. Từ chối khoảng ngày đảo ngược hoặc bãi ngoài quyền.
