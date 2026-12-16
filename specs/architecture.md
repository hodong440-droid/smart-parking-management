# Kiến trúc và lộ trình triển khai

[Mục lục](README.md) · [ERD và từ điển SQL](database.md) · [Quyết định](decisions.md)

## Hệ thống hiện tại

```mermaid
flowchart TB
  Guest["Khách · tìm bãi và mã riêng"] --> Web["Razor, Bootstrap và JavaScript"]
  Team["Nhân viên, chủ bãi, quản trị"] --> Web
  Web --> Map["Leaflet, Three.js · bản đồ và lưới"]
  Map --> Online["Nền bản đồ, tìm địa chỉ và chỉ đường"]
  Web --> OCR["Tesseract.js · ảnh tại trình duyệt"]
  OCR --> Staff["Nhân viên kiểm tra"]
  Staff --> Web
  Web --> MVC["ASP.NET Core MVC · .NET 10"]
  Gate["API cổng có khóa"] --> MVC
  MVC --> Auth["Cookie, vai trò, kiểm tra theo bãi"]
  MVC --> Booking["BookingController"]
  Booking --> GuestSvc["GuestAccess và IOtpSender"]
  Booking --> Route["RouteService · mẫu hoặc OSRM"]
  Booking --> Ops["ParkingOperations"]
  MVC --> Ops
  Ops --> Avail["Availability"]
  Ops --> Price["PricingService"]
  MVC --> EF["AppDbContext · EF Core"]
  Ops --> EF
  Worker["StaleSessionCleanupService"] --> EF
  EF --> DB[("SQL Server Express · SmartParking_Local")]
```

Đây là một ứng dụng MVC triển khai cùng tiến trình. Tài khoản nội bộ dùng cookie. Khách xác minh OTP khi đặt, khôi phục suất hoặc tra phí bằng biển và SĐT theo D05. Luồng định vị yêu cầu cho phép sử dụng vị trí. Lộ trình ngoài cần mạng. Sơ đồ, biểu đồ và OCR có thư viện cục bộ. Giao diện 3D cần WebGL.

| Ranh giới | Trách nhiệm và điểm cần chú ý |
|---|---|
| [Program](../Program.cs) | Đăng ký dịch vụ, xác thực, giới hạn yêu cầu. Môi trường Development cho phép demo. Khởi động thông thường không tự nạp dữ liệu. |
| [Home](../Controllers/HomeController.cs) | Danh sách bãi đã duyệt, sơ đồ và sức chứa. GET /Home/Capacity trả trạng thái phục vụ giao diện. Khi ghi luôn kiểm lại trên máy chủ. |
| [Booking](../Controllers/BookingController.cs) | POST /Booking/Estimate, Otp, Confirm, Cancel. OTP trong bộ nhớ một tiến trình. Khởi động lại cần xin mã mới. |
| [API](../Controllers/ApiController.cs) | POST /api/public/otp và verify. X-Parking-Access trong bộ nhớ cấp quyền cho /api/public/lookup, /api/payments/quote và /api/payments/demo. /api/public/close thu hồi quyền. Cổng và webhook cần khóa ngoài Git. |
| [Giao dịch](../Services/ParkingOperations.cs) | Ghi giữ, nhận xe và trả xe trong giao dịch SQL dùng khóa ứng dụng. Khóa hiện dùng chung toàn hệ thống, cần đo khi nhiều bãi cùng thao tác. |
| [Sức chứa](../Services/Availability.cs) | Kiểm tra giờ, BFS từ cổng, số xe, suất và tình trạng ô. Không dùng số hiển thị cũ để xác nhận đặt. |
| [Tác vụ nền](../Services/StaleSessionCleanupService.cs) | Kiểm tra mỗi 30 phút và đánh dấu lượt lâu. Hết hạn HELD được xét ngay khi đọc, cập nhật trạng thái khi ghi. |
| Quản trị và chủ bãi | Một số thao tác đang ghi trực tiếp qua EF. Cần đồng bộ thay đổi trạng thái bãi với khóa giao dịch, tránh nhận xe ngay sau khóa. |

## Mô hình bổ sung dự kiến

Các tên sau là phương án thiết kế. Không có bảng nào dưới đây được tạo trong đợt viết đặc tả.

| Thứ tự | Đề xuất | Chuyển đổi và ràng buộc |
|---|---|---|
| 1 · 003, 011 | Phiên bản xác thực trên Users và AuditEvents | Đọc được tài khoản cũ, nâng định dạng sau đăng nhập hợp lệ. Ghi tác nhân và đối tượng, không ghi bí mật. |
| 2 · 004, 012 | Incidents | Gắn bãi và đối tượng, một sự cố mở cùng loại trên cùng đối tượng. Không thay trạng thái cũ ngoài bằng chứng xác minh. |
| 3 · 008 | Quy tắc giá theo lượt và nguồn PaymentTransactions | Đánh dấu lượt cũ theo chính sách cũ, tách nguồn lịch sử chưa biết. Kiểm tra lại tất cả tổng trước phát hành. |
| 4 · 009, 010 | ServiceRenewals và truy vấn báo cáo | Mã yêu cầu duy nhất, giá tại lúc xác nhận, hạn trước và sau. Hạn hiện tại làm mốc đầu, không tạo doanh thu giả. |
| Theo nhu cầu · 005, 007 | StaffAssignments và lịch sử đổi ô | Chỉ cần khi yêu cầu truy vết theo thời điểm. Không suy ngược từ nhãn ca hoặc ô cuối. |

## Trình tự phát triển đề xuất

1. Bổ sung kiểm thử hồi quy của 001 và 002. Xử lý quyền 003 và nền nhật ký 011 trước thao tác nhạy cảm.
2. Hoàn thiện duyệt bãi 004, phân công 005 và ngoại lệ 012. Kiểm tra khóa đồng thời với đặt và nhận xe.
3. Kiểm thử tích hợp cổng 006 và sơ đồ 007. Có thể đo OCR ngoại tuyến ngay khi chuẩn bị dữ liệu.
4. Đồng bộ giá 008, số liệu thu phí 009 và gia hạn 010. Đối soát riêng hai nguồn, kiểm tra chênh lệch và truy vết 011.
5. Chạy [bộ kiểm thử](testing.md), ghi kết quả và chỉ đánh dấu task có bằng chứng. Chưa có cam kết ngày hoàn thành.

## Quy trình cập nhật và khôi phục

Kiểm tra đúng kết nối và phiên bản migration. Tạo database thử riêng, áp dụng từ trạng thái hiện tại và từ cơ sở trống, so số dòng, tổng tiền, lượt mở, ô, suất và khóa duy nhất. Đọc SQL sinh ra trước khi chạy. Trước thay đổi Local, tạo bản sao lưu mới có checksum và xác minh. Tạm dừng ghi, cập nhật, chạy kiểm tra và đối chiếu số liệu. Nếu sai, cô lập lần ghi mới, khôi phục bản sao vào database riêng rồi so sánh trước khi chuyển lại. Giữ phiên bản mã tương ứng. Không dùng bản sao trước 001–002 để ghi đè giao dịch phát sinh sau đó.
