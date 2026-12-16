# Quy chuẩn giao diện đề xuất

[Mục lục](README.md) · [Phân quyền](permissions.md)

## Ngôn ngữ và thành phần

Dùng tiếng Việt có dấu. Dùng “suất giữ” cho cam kết trước cổng, “ô đỗ” cho vị trí trên sơ đồ, “lượt gửi” cho xe đã vào. Gắn nhãn “Mô phỏng” cạnh OTP, quãng đường mẫu, thanh toán và gia hạn thử. Mã kỹ thuật có thể xuất hiện trong chi tiết quản trị.

| Mục đích | Quy ước |
|---|---|
| Chữ và nền | Kế thừa Bootstrap, phông hệ thống dự phòng. Màu chữ chính #102E47, phụ #51667A, nền trắng. Chữ nội dung 16 px, phụ 14 px, tiêu đề 24–40 px. |
| Hành động | Xanh #2563B9 cho bước chính. Một hành động chính mỗi khối. Xác nhận trước khi hủy suất, tạm khóa hoặc giải phóng ô. |
| Khoảng cách | Các bước 4, 8, 12, 16, 24, 32 px. Thẻ bo 16–18 px, ô nhập và nút 10 px. |
| Trạng thái | Xanh kèm chữ cho khả dụng, đỏ kèm lý do cho từ chối, vàng cho chờ, xám cho đóng hoặc bảo trì. Không chỉ dựa vào màu. |
| Số liệu | 25.000 đ, 2,4 km, 7 phút. Hạn giữ ghi giờ tuyệt đối và đếm ngược. Hiện ngày khi qua đêm. Báo cáo nêu bãi, kỳ và nguồn. |

## Theo màn hình

| Màn hình | Thứ tự thông tin và tương tác |
|---|---|
| Trang chủ | Tìm, sắp xếp, chọn nguồn vị trí. Thẻ có tên, địa chỉ, giờ, giá, miễn, số suất, quãng đường và hạn. Chọn thẻ làm nổi ghim tương ứng và ngược lại. |
| Hộp giữ chỗ | Tên bãi và thời lượng trước biển và số điện thoại. Báo chưa trừ chỗ khi chờ OTP. Chặn bấm lặp. Mã kết quả dễ sao chép, tải QR và hủy. |
| Tra phí | Nhập biển, SĐT của lượt và OTP. Khách không có SĐT trả tại cổng. Hiển thị ô nếu có, thời gian gửi, cách làm tròn, số đã trả, còn thu và hạn báo giá. Tách rõ “Đã trả, chờ ra” và “Đã ra”. |
| Cổng | Vùng ảnh cạnh biển, mã và lý do sửa. Giữ ảnh khi xác nhận đến. Phân biệt rõ xe vào và xe ra. Đặt ngoại lệ quá hạn ở đầu danh sách. |
| Sơ đồ | Chú giải trống, có xe, đã gán, bảo trì và đích. Hiện tầng, lối đi và chế độ mô phỏng. Khi 3D không khả dụng cần có phương án 2D. |
| Chủ bãi | Tên bãi đang thao tác luôn thấy được. Tách cấu hình hạ tầng, ca trực, phí đỗ và gói dịch vụ. |
| Quản trị | Hiển thị bãi, chủ, trạng thái trước và sau, ảnh hưởng đến xe và suất trước khi khóa. Nhật ký chỉ đọc, lọc được và che dữ liệu nhạy cảm. |

## Trạng thái bắt buộc khi nghiệm thu

- Đang tải dùng chỉ báo tiến trình. Khi lỗi tải sức chứa, chuyển “Đang xác minh” và cho thử lại. Không hiển thị 0 như một kết quả đã xác nhận.
- Khi khách từ chối GPS, giữ danh sách và giá. Khi camera bị chặn, cho nhập tay hoặc tải ảnh. Khi mạng lỗi lúc xác nhận, hướng dẫn tìm lại mã trước khi tạo yêu cầu khác.
- Khi không có kết quả, cho đặt lại bộ lọc. Khi hết chỗ, đóng cửa hoặc tạm khóa, nêu lý do và lối về danh sách. Không để nút giữ hoạt động.
- Kiểm thử ở 390, 768 và 1360 px. Màn hình nhỏ xếp một cột, bản đồ và danh sách có thể cuộn, bảng rộng cuộn trong khung riêng. Không để QR hoặc mã dài đẩy tràn trang.
- Dùng bàn phím để đi hết luồng giữ. Có nhãn từng ô nhập, chỉ báo focus, thông báo lỗi được đọc, Escape đóng hộp và trả focus. Mục tiêu vùng bấm 44 × 44 px. Kiểm tra phóng to 200% và thao tác khi không dùng chuột.

Đối chiếu với [giao diện chung](../Views/Shared/_Layout.cshtml), [kiểu trang khách](../wwwroot/css/parking.css) và [hộp thao tác](../wwwroot/js/parking.js). Đây là tiêu chí thiết kế, chưa phải chứng nhận mọi màn hình đều đạt.
