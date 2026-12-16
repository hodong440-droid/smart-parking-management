# Giai đoạn A · Kiểm tra trước demo

Ngày 16/12/2026 · [Báo cáo ban đầu](https://github.com/hodong440-droid/smart-parking-management/blob/60179f6e55e26a7105a33986cc3024e69a744d90/specs/bao-cao-tong-the-ef5e22f.md) · [Quyết định nghiệp vụ](decisions.md) · [Nghiệm thu tổng thể](acceptance-register.md)

## Kết quả theo đầu việc

| Mục | Kết quả kiểm tra | Bằng chứng |
|---|---|---|
| A1 · Giờ và giá | Chọn 24/7, giờ qua đêm và hai mốc giờ. Từ chối giờ trùng, giá âm, giá 0 chưa xác nhận, trần âm, thiếu phút miễn, đơn vị 0. Dữ liệu nhập sai còn trên biểu mẫu để sửa. | [Quy tắc](../tests/Rules/Program.cs), [biểu mẫu](../wwwroot/js/lot-terms.js) |
| A2 · Suất đã xác nhận | Giờ đóng 22:00 xung đột suất hết hạn 22:02 bị chặn. Đã đến 21:59 được hoàn tất 22:01 nếu bãi còn được duyệt. Hết thời gian đối chiếu sau khi đóng cửa thì giữ suất để xử lý. Vãng lai và xe ở bãi tạm khóa không có ngoại lệ này. | [Kiểm tra tại cổng](../Services/Availability.cs), [thử HTTP và SQL](../tests/Acceptance/phase-a.cjs) |
| A3 · Thông tin công khai | Cùng hiển thị Đã đóng cửa trên ba trang. Đổi giờ ở trang chủ bãi, quay lại bảng giá ở phiên khác thấy trạng thái mới. Bãi đổi giá trong lúc khách đặt thì từ chối xác nhận cũ. 65 phút, miễn 15 phút và giá 25.000đ mỗi giờ cho kết quả dự tính 25.000đ. | [Edge](../tests/Acceptance/phase-a.cjs), [trang khách](../tests/Acceptance/home.cjs) |
| A4 · Đối soát | Bộ cân đối có chứng từ mô phỏng 50.000đ, không có ô báo bận độc lập. Bộ ngoại lệ có khoản thiếu chứng từ 50.000đ, ô bận độc lập và một lượt hết hạn chưa có giờ ra. Màn hình nhân viên liệt kê ô bận chưa gắn lượt. | [Bộ cân đối](../tests/Acceptance/phase-a.cjs), [bộ ngoại lệ](../tests/Acceptance/exceptions.cjs) |

## Điều kiện và giới hạn

- Giá dự kiến dùng khoảng 1–1.440 phút, trừ miễn một lần và áp trần 24 giờ đầu. Giá chính thức áp dụng khi tiếp nhận xe theo D01. Khi trang chủ gửi phiên bản thông tin bãi, máy chủ so lại trong giao dịch ghi suất. Yêu cầu cũ không có trường revision vẫn được hỗ trợ.
- Thời gian vận hành dùng múi giờ địa phương của máy chủ. Hạn giữ dùng UTC. Khi còn xe ARRIVED, yêu cầu xử lý trước khi sửa giờ. Trường hợp khẩn cấp dùng tạm khóa theo D03.
- Trang hiển thị kiểm tra lại sau 30 giây. Thay đổi thông tin bãi có thể tải lại trang. Trang chủ hoãn tải lại khi đang mở hộp thoại. Dữ liệu tức thời vẫn kiểm tra ở máy chủ khi xác nhận.
- Release không lỗi và không cảnh báo. 70/70 kiểm tra quy tắc đạt. Đã chạy các bộ PhaseOne, PhaseTwoThree và PhaseFour trong đợt này. Không phát sinh migration. Kết quả này không thay thế đợt chạy lại toàn bộ 53 ca hay kiểm chứng ngoài thực địa.

Các bài [tranh suất và OTP](../tests/Acceptance/boundaries.cjs) và [giao diện theo vai trò](../tests/Acceptance/screens.cjs) đã đạt trên bộ thử riêng. Hai yêu cầu tranh suất cuối chỉ một yêu cầu thành công. Edge kiểm tra 19 lượt mở trang theo vai trò, ảnh OCR tổng hợp và ảnh trắng. Không mở webcam thật trong đợt này. Đã dọn máy chủ và database thử.

## Dựng lại dữ liệu trên SQL thử

Chọn một database **mới**, tên SmartParking_Test_P23_ nối 8 chữ số hex viết hoa. Cấu hình Development, DefaultConnection và SP_TEST_DB cùng trỏ đến database này. Chạy migration, đặt mật khẩu seed ngẫu nhiên trong môi trường và dùng một trong hai tùy chọn sau.

| Tham số sau dotnet run -- | Công dụng |
|---|---|
| `--seed-demo --balanced` | Dữ liệu cân đối. Chạy tests/Acceptance/phase-a.cjs trên localhost cổng 5177 rồi tests/Acceptance/home.cjs. |
| `--seed-demo --exceptions` | Dữ liệu ngoại lệ. Chạy tests/Acceptance/exceptions.cjs trên cơ sở dữ liệu thử này. |

Hai tùy chọn chỉ dùng được với tên database có tiền tố SmartParking_Test_. Không trộn hai bộ. Seed dừng nếu đã có tài khoản hoặc bãi. Bộ mặc định vẫn phục vụ kiểm thử cũ. Xem [điều kiện công cụ](release-check.md). Không sử dụng các lệnh tạo mẫu để sửa khoản chênh lịch sử trên Local.
