# Smart Parking Management System

**Hệ thống quản lý nhiều bãi đỗ ô tô**

Đồ án thực tập chuyên ngành Công nghệ thông tin · [Hồ Sỹ Đông](https://github.com/hodong440-droid)

[Hướng dẫn chạy](HUONG_DAN.md) · [Giao diện](#giao-diện) · [Kiến trúc MVC](sprints/03.md) · [Kế hoạch 9 tuần](PROJECT_PLAN.md) · [GitHub Issues](https://github.com/hodong440-droid/smart-parking-management/issues?q=is%3Aissue)

SmartParking giúp tài xế tìm bãi đỗ trên bản đồ, xem giá và giữ chỗ trước khi đến. Nhân viên dùng biển số để nhận xe và tính phí. Chủ bãi theo dõi số xe đang gửi và doanh thu của từng bãi.

![Trang chủ SmartParking với danh sách bãi tại Vinh, giá gửi xe và vị trí trên bản đồ](docs/images/trang-chu.jpg)

## Chức năng

| Người dùng | Công việc |
| --- | --- |
| Tài xế | Tìm bãi, xem giá và số chỗ trống, xem đường đi, giữ chỗ, tra phí và thanh toán |
| Nhân viên | Giám sát hai camera cổng IN/OUT, nhận diện tự động qua video mô phỏng; xử lý ngoại lệ và thu phí |
| Chủ bãi | Quản lý bãi, sức chứa, nhân viên và bảng giá, gia hạn gói dịch vụ, xem doanh thu, giờ cao điểm và đối soát |
| Quản trị viên | Duyệt hoặc tạm dừng nhận xe tại bãi, quản lý tài khoản, gói dịch vụ, xem nhật ký và điều khiển diễn tập trên dữ liệu mẫu |

### Từ lúc giữ chỗ đến khi xe ra

1. Tài xế chọn bãi, nhập biển số và xác minh số điện thoại bằng OTP. Hệ thống giữ một suất trong thời gian hiển thị trên màn hình.
2. Camera IN nhận diện biển số, đối chiếu đặt chỗ hoặc sức chứa cho khách vãng lai, ghi giờ vào và mở barie mô phỏng. Tài xế tự chọn ô trống; không giám sát hay gán ô.
3. Khách vãng lai có thể gửi xe trực tiếp, không cần tài khoản, vé hay số điện thoại. Để tra phí trên web, khách cần xác minh bằng OTP gửi tới số đã liên kết với lượt gửi.
4. Camera OUT đối chiếu lượt và tính phí theo thời gian từ cổng vào; làm tròn theo giờ, trừ cọc nếu có. Thanh toán đủ mới ghi nhận qua cổng mô phỏng và trả suất. Nhân viên xử lý ngoại lệ.

## Giao diện

Ảnh chụp từ ứng dụng chạy với dữ liệu mẫu. Tên tài khoản và biển số trong ảnh đều là dữ liệu giả lập.

| Tìm bãi trên bản đồ | Giữ chỗ bằng OTP |
| --- | --- |
| ![So sánh các bãi và xem vị trí cổng trên bản đồ](docs/images/tim-bai.jpg) | ![Nhập biển số và số điện thoại để giữ chỗ](docs/images/giu-cho.jpg) |
| **Nhân viên tiếp nhận xe** | **Giám sát camera mô phỏng** |
| ![Nhân viên kiểm tra biển số và lượt gửi](docs/images/nhan-vien.jpg) | ![Màn hình mô phỏng camera tại cổng vào và cổng ra](docs/images/camera.jpg) |
| **Chủ bãi** | **Quản trị viên** |
| ![Doanh thu và hoạt động của bãi](docs/images/chu-bai.jpg) | ![Tổng quan các bãi và tài khoản trên hệ thống](docs/images/quan-tri.jpg) |

## Công nghệ

| Thành phần | Công nghệ |
| --- | --- |
| Ứng dụng web | C#, ASP.NET Core MVC trên .NET 10 |
| Giao diện | Razor, Bootstrap, CSS, JavaScript |
| Dữ liệu | SQL Server, Entity Framework Core |
| Bản đồ và định tuyến | Leaflet, OpenStreetMap, OSRM |
| Cập nhật số chỗ và bảng điều hành | SignalR và API theo quyền |
| Đọc biển số | Python FastAPI + PaddleOCR cục bộ; Tesseract.js dự phòng |

## Cơ sở dữ liệu

Sơ đồ rút gọn cho một lượt gửi xe. Khi xe quay lại, hệ thống dùng lại mã xe và tạo lượt gửi mới. Mỗi lượt có giờ vào, giờ ra và giao dịch riêng.

```mermaid
erDiagram
    Vehicles ||--o{ ParkingSessions : "có lượt gửi"
    ParkingLots ||--o{ Reservations : "nhận đặt chỗ"
    ParkingLots ||--o{ ParkingSessions : "ghi nhận lượt gửi"
    ParkingLots ||--o{ ParkingMapCells : "sơ đồ lịch sử (nếu có)"
    Reservations |o--o| ParkingSessions : "chuyển thành"
    ParkingMapCells |o--o{ ParkingSessions : "được gán cho"
    ParkingSessions ||--o{ PaymentTransactions : "ghi nhận thanh toán"
```

[ERD đầy đủ và từ điển dữ liệu](sprints/ERD.md) · [Use Case và sơ đồ trình tự](sprints/03.md#use-case-theo-vai-trò)

## Tiến độ thực tập

| Giai đoạn | Nội dung |
| --- | --- |
| [Tuần 1–6](MoTaCongViec.md) | Khảo sát, thiết kế dữ liệu, phân quyền và rà soát mã nguồn ban đầu |
| [Tuần 7](https://github.com/hodong440-droid/smart-parking-management/issues/7) | Công bố mã nguồn, kiểm tra [bản đồ](https://github.com/hodong440-droid/smart-parking-management/issues/8) và xử lý [suất quá hạn tại cổng](https://github.com/hodong440-droid/smart-parking-management/issues/12) |
| [Tuần 8](https://github.com/hodong440-droid/smart-parking-management/issues/9) | Kiểm tra luồng gửi xe, gia hạn gói, đối soát và báo cáo doanh thu |
| [Tuần 9](https://github.com/hodong440-droid/smart-parking-management/issues/10) | Kế hoạch đóng gói, quay video và diễn tập bảo vệ |

Các tuần được nhóm theo kế hoạch thực tập. Hồ sơ tuần 1–6 được bổ sung sau kỳ báo cáo. Mỗi Issue ghi kết quả và thời điểm thực hiện.

## Chạy thử

Chuẩn bị .NET SDK 10.0.405, SQL Server và dotnet-ef 10.0.8. Làm theo [hướng dẫn tạo cơ sở dữ liệu và nạp dữ liệu mẫu](HUONG_DAN.md) trước lần chạy đầu tiên. Tệp [SmartParking.sql](database/SmartParking.sql) cho phép tạo cấu trúc cơ sở dữ liệu trên SQL Server mới; không chứa dữ liệu cá nhân.

```powershell
powershell -ExecutionPolicy Bypass -File .\start.ps1 -EnableDemoOtp
```

Mở [trang chủ](http://localhost:5075) và chọn **Dùng vị trí xe** để tính đường và kiểm tra điều kiện giữ suất. Khi chưa cấp quyền định vị, bạn vẫn xem được các bãi và giá. Nhân viên, chủ bãi và quản trị viên dùng [trang đăng nhập](http://localhost:5075/Account/Login).

### Phạm vi bản demo

- OTP, thanh toán và gia hạn gói dịch vụ được mô phỏng. Không gửi SMS hay chuyển tiền thật.
- Nhân viên có thể đọc biển số từ ảnh hoặc webcam và kiểm tra lại trước khi nhận xe. [Nhận diện liên tục qua webcam](https://github.com/hodong440-droid/smart-parking-management/issues/25) là hạng mục riêng.
- Bản đồ đường phố và tính tuyến cần Internet. Tọa độ cổng trong bộ dữ liệu mẫu dùng để diễn tập. Độ chính xác của vị trí cổng và nhận diện biển số [chưa được kiểm chứng ngoài thực địa](https://github.com/hodong440-droid/smart-parking-management/issues/11).
