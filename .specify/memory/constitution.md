# SmartParking Constitution

## Core Principles

### I. Một cách tính sức chứa cho mọi màn hình

Bãi thường đếm lượt, bãi có sơ đồ chỉ sử dụng ô tiếp cận được. Xe đã trả phí nhưng chưa ra vẫn chiếm chỗ. Khi trạng thái mâu thuẫn, báo cần đối chiếu và ngừng nhận thêm.

### II. Giữ suất trước, gán ô khi vào

Khách đi ô tô giữ một suất chung ở một bãi. Chỉ xác nhận sau khi kiểm tra OTP, lộ trình, giờ mở cửa và số chỗ trên máy chủ. Nhận xe, đổi ô, hủy, hết hạn và trả xe phải bảo toàn sức chứa, kể cả khi gửi lại yêu cầu hoặc tranh suất cuối.

### III. Bảo vệ khách và phân quyền theo bãi

Khách không cần tài khoản. Theo D05, xe vãng lai không cần vé hoặc số điện thoại. Mã đặt chỉ dùng cho suất giữ. Tra phí trực tuyến cần đúng biển và xác minh OTP qua số điện thoại gắn với lượt. Xe không có số điện thoại xử lý tại cổng. Không công khai hành trình hoặc chi phí qua biển số. Nhân viên chỉ thao tác trong bãi được phân công. Chủ bãi chỉ sửa bãi của mình.

### IV. Phân biệt dữ liệu mẫu và thực tế

Ghi rõ lộ trình, OTP và thanh toán mô phỏng. Không dùng lộ trình mẫu để chấp nhận đặt tại cổng thật. OCR hỗ trợ đối chiếu biển ô tô, nhân viên xác nhận trước khi ghi lượt và ghi lý do khi sửa kết quả.

### V. Bảo toàn dữ liệu

Phát triển trên SmartParking_Local. Thử thao tác phát sinh dữ liệu trên cơ sở dữ liệu tách biệt. Trước khi cập nhật Local, kiểm tra migration và sao lưu. Không thay đổi SmartParking_Dev hoặc SmartParkingDB. Giữ khóa và cấu hình riêng ngoài Git.

## Nền tảng

Dự án dùng ASP.NET Core MVC, .NET 10, EF Core và SQL Server. Ưu tiên tái sử dụng dịch vụ nghiệp vụ chung giữa web và API. Ghi lại tác động đến dữ liệu cũ nếu thay đổi mô hình.

## Quy trình và nghiệm thu

Mỗi tính năng có spec.md, plan.md và tasks.md trong cùng thư mục specs/NNN-ten-tinh-nang. Viết bằng tiếng Việt. Khi chưa rõ quyết định nghiệp vụ quan trọng, làm rõ với chủ đồ án. Đối chiếu đặc tả, kế hoạch và task trước khi sửa. Ghi lại cách kiểm thử và các phần chưa xác minh. Phân biệt hoàn thành mã với nghiệm thu thực địa.

## Governance

Khi đổi nguyên tắc, cập nhật phiên bản, lý do và các đặc tả chịu ảnh hưởng. Tăng phiên bản lớn cho thay đổi không tương thích, phiên bản nhỏ cho nguyên tắc mới và bản vá khi chỉ làm rõ câu chữ.

**Version**: 1.0.1 | **Ratified**: 2026-12-15 | **Last Amended**: 2026-12-15
