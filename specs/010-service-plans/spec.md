# 010 · Gói dịch vụ và gia hạn mô phỏng

**Dự thảo nghiệm thu · 15/12/2026** · [Kế hoạch](plan.md) · [Task](tasks.md) · [Kiểm thử liên tính năng](../testing.md)

Chủ bãi xem hạn và gia hạn gói trong demo. Quản trị viên kiểm tra sổ gia hạn tách biệt với tiền gửi xe.

## Hiện trạng đã đối chiếu

ServiceRenewals lưu gia hạn mô phỏng, điều chỉnh và số dư đầu kỳ. Có kiểm tra giá, hạn, yêu cầu trùng và chênh lệch với hạn hiện hành.

## Tình huống và yêu cầu mục tiêu

Các tiêu chí dưới đây là điều kiện nghiệm thu. Phần chưa có trong hiện trạng là đề xuất.

### US1 · Xem và gia hạn · P1

Chủ bãi cần biết rõ hạn mới trước khi xác nhận.

- **FR-01** · Gói đã ẩn không nhận gia hạn mới. Kiểm tra quyền và điều kiện lại tại lúc xác nhận.
- **AC-01** · Gói còn hạn đến 15/03/2027, kỳ tháng, gia hạn 2 kỳ thì hạn mới là 15/05/2027. Gửi lại cùng yêu cầu giữ nguyên hạn và chỉ có một chứng từ.
- **AC-02** · Nếu gói bị ẩn hoặc giá thay đổi sau lúc xem, yêu cầu xác nhận lại, không tự ghi thu.

### B01 · Báo giá trước khi xác nhận

- **AC-05** · Quy ước gói 30 ngày bằng một tháng lịch. Gói khác nhân số ngày với số kỳ. Khi chọn hai tháng từ 31/01/2028, cộng trực tiếp đến 31/03/2028. Nếu chọn một tháng, hạn là 29/02/2028.
- **AC-06** · Mỗi báo giá mới có mã riêng, hiệu lực tối đa 5 phút theo thiết kế đợt này. Nếu gói đang còn hạn và hết hạn sớm hơn, báo giá dừng ngay tại mốc đó. Với gói đã hết hạn, lấy thời điểm phát hành báo giá làm mốc tính để người dùng nhận đúng hạn đã xem. Hiển thị giờ Việt Nam. Chủ bãi có thể cập nhật báo giá trước khi gửi.
- **AC-07** · Thiếu mã, đổi nội dung, gói bị ẩn hoặc điều khoản thay đổi thì không ghi chứng từ mới. Hai xác nhận đồng thời cùng nội dung chỉ ghi một lần. Gửi lại đúng yêu cầu đã hoàn thành khi vẫn có quyền thì trả chứng từ cũ, kể cả sau khi ẩn gói. Báo giá khác dựa trên hạn cũ không thể cộng kỳ lần nữa.

### US2 · Đối soát gói · P1

Quản trị viên cần biết khoản nào là gia hạn mô phỏng, khoản nào là chỉnh hạn thủ công.

- **FR-02** · Mỗi thay đổi có nguồn, người thao tác và lý do khi chỉnh thủ công.
- **AC-03** · Điều chỉnh ngày hết hạn bằng quyền quản trị sinh dòng điều chỉnh không tính tiền, giữ được lịch sử hạn trước và sau.
- **AC-04** · Nếu hạn hiện tại khác hạn cuối được ghi sổ thì đưa vào danh sách chênh. Gói cũ chưa có sổ được đánh dấu số dư đầu kỳ.

## Ngoại lệ

Hết hạn thuê bao không tự đóng lượt, xóa xe hoặc ngăn trả xe. Khi hạ hạn mức, giữ dữ liệu cũ và báo vượt hạn.

## Tiêu chí thành công

**SC-01** · Mỗi thay đổi hạn sau triển khai truy được về đúng một chứng từ hoặc điều chỉnh, không tăng doanh thu phí xe.

## Đổi xuống gói thấp hơn

Trước khi xác nhận, chủ bãi và quản trị viên xem tên bãi và các hạn mức bị vượt. Mỗi mục ghi số đang dùng trên giới hạn gói. Bằng hạn mức hoặc không giới hạn thì không cảnh báo. Cho phép tiếp tục đổi gói và giữ nguyên dữ liệu cũ.

Số bãi của chủ và số ô mỗi bãi là hạn mức dự kiến. Giới hạn làn camera và tài khoản nhân viên áp dụng khi thêm mới. Xuất Excel/PDF vẫn là chức năng dự kiến.

## Quyết định và giới hạn

D02 đã chốt gia hạn mô phỏng và đối soát. Chính sách giới hạn tính năng khi hết hạn vẫn cần chốt riêng.

Xem [sổ quyết định](../decisions.md) và [ma trận phân quyền](../permissions.md).
