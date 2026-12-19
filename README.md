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
| Nhân viên | Đọc biển số từ ảnh hoặc webcam, xác nhận xe vào, gán hoặc đổi ô đỗ, thu phí và xác nhận xe ra |
| Chủ bãi | Quản lý bãi, sơ đồ, nhân viên và bảng giá, gia hạn gói dịch vụ, xem doanh thu và đối soát |
| Quản trị viên | Duyệt hoặc tạm dừng nhận xe tại bãi, quản lý tài khoản, gói dịch vụ và xem nhật ký hệ thống |

### Từ lúc giữ chỗ đến khi xe ra

1. Tài xế chọn bãi, nhập biển số và xác minh số điện thoại bằng OTP. Hệ thống giữ một suất trong thời gian hiển thị trên màn hình.
2. Tại cổng, nhân viên xác nhận biển số. Nếu xe đã giữ chỗ, hệ thống chuyển suất đó thành lượt gửi. Bãi thường đếm lượt vào và ra. Bãi có sơ đồ còn theo dõi xe theo từng ô.
3. Khách vãng lai có thể gửi xe trực tiếp, không cần tài khoản, vé hay số điện thoại. Để tra phí trên web, khách cần xác minh bằng OTP gửi tới số đã liên kết với lượt gửi.
4. Nhân viên kiểm tra thanh toán và xác nhận xe ra. Lúc này hệ thống mới cộng lại chỗ trống.

## Giao diện

Ảnh chụp từ ứng dụng chạy với dữ liệu mẫu. Tên tài khoản và biển số trong ảnh đều là dữ liệu giả lập.

| Tìm bãi trên bản đồ | Giữ chỗ bằng OTP |
| --- | --- |
| ![So sánh các bãi và xem vị trí cổng trên bản đồ](docs/images/tim-bai.jpg) | ![Nhập biển số và số điện thoại để giữ chỗ](docs/images/giu-cho.jpg) |
| **Sơ đồ 2D và đường đến ô đỗ** | **Mô hình bãi đỗ 3D** |
| ![Đường đi từ cổng vào tới ô B2](docs/images/so-do-2d.jpg) | ![Mô hình 3D của bãi đỗ mẫu](docs/images/so-do-3d.jpg) |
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
| Đọc biển số | Tesseract.js chạy trên trình duyệt |

## Cơ sở dữ liệu

Sơ đồ rút gọn cho một lượt gửi xe. Khi xe quay lại, hệ thống dùng lại mã xe và tạo lượt gửi mới. Mỗi lượt có giờ vào, giờ ra và giao dịch riêng.

```mermaid
erDiagram
    Vehicles ||--o{ ParkingSessions : "có lượt gửi"
    ParkingLots ||--o{ Reservations : "nhận đặt chỗ"
    ParkingLots ||--o{ ParkingSessions : "ghi nhận lượt gửi"
    ParkingLots ||--o{ ParkingMapCells : "có ô trên sơ đồ"
    Reservations |o--o| ParkingSessions : "chuyển thành"
    ParkingMapCells |o--o{ ParkingSessions : "được gán cho"
    ParkingSessions ||--o{ PaymentTransactions : "ghi nhận thanh toán"
```

[Xem ERD đầy đủ và từ điển dữ liệu](sprints/ERD.md)

## Tiến độ thực tập

| Giai đoạn | Nội dung |
| --- | --- |
| [Tuần 1–6](MoTaCongViec.md) | Khảo sát, thiết kế dữ liệu, phân quyền và rà soát mã nguồn ban đầu |
| [Tuần 7](https://github.com/hodong440-droid/smart-parking-management/issues/7) | Công bố mã nguồn, kiểm tra [bản đồ](https://github.com/hodong440-droid/smart-parking-management/issues/8) và xử lý [suất quá hạn tại cổng](https://github.com/hodong440-droid/smart-parking-management/issues/12) |
| [Tuần 8](https://github.com/hodong440-droid/smart-parking-management/issues/9) | Kiểm tra luồng gửi xe, gia hạn gói, đối soát và báo cáo doanh thu |
| [Tuần 9](https://github.com/hodong440-droid/smart-parking-management/issues/10) | Kế hoạch đóng gói, quay video và diễn tập bảo vệ |

Các tuần được nhóm theo kế hoạch thực tập. Hồ sơ tuần 1–6 được bổ sung sau kỳ báo cáo. Mỗi Issue ghi kết quả và thời điểm thực hiện.

## Chạy thử

Chuẩn bị .NET SDK 10.0.405, SQL Server và dotnet-ef 10.0.8. Làm theo [hướng dẫn tạo cơ sở dữ liệu và nạp dữ liệu mẫu](HUONG_DAN.md) trước lần chạy đầu tiên.

```powershell
dotnet run --launch-profile http
```

Mở [trang chủ](http://localhost:5075) và chọn **Lộ trình mẫu** để thử giữ chỗ khi không dùng GPS. Nhân viên, chủ bãi và quản trị viên dùng [trang đăng nhập](http://localhost:5075/Account/Login).

### Phạm vi bản demo

- OTP, thanh toán và gia hạn gói dịch vụ được mô phỏng. Không gửi SMS hay chuyển tiền thật.
- Nhân viên có thể đọc biển số từ ảnh hoặc webcam và kiểm tra lại trước khi nhận xe. [Nhận diện liên tục qua webcam](https://github.com/hodong440-droid/smart-parking-management/issues/25) là hạng mục riêng.
- Bản đồ đường phố và tính tuyến cần Internet. Tọa độ cổng trong bộ dữ liệu mẫu dùng để diễn tập. Độ chính xác của vị trí cổng, nhận diện biển số và trạng thái ô đỗ [chưa được kiểm chứng ngoài thực địa](https://github.com/hodong440-droid/smart-parking-management/issues/11).

## Nguồn và ghi công

Phát triển từ [SmartParking của flvohuy-a11y](https://github.com/flvohuy-a11y/SmartParking/tree/0f923b77a4eeb73a0b7f4c917f7f18e45800bb7e), tác giả bản nền **SmartParking Dev**. Hồ Sỹ Đông thực hiện phần mở rộng đồ án.

[Thư viện và giấy phép đi kèm](wwwroot/lib)

<details>
<summary>Nguồn ảnh minh họa trên website</summary>

Ảnh công khai trên Unsplash theo [giấy phép Unsplash](https://unsplash.com/license), tải ngày 15/12/2026 và phục vụ từ wwwroot/images. Đây là hình minh họa, chưa phải ảnh khảo sát tại Vinh.

- [parking-aerial.jpg](https://unsplash.com/photos/an-aerial-view-of-a-parking-lot-with-cars-parked-in-it-FS0JHdxsQHc)
- [garage.jpg](https://unsplash.com/photos/empty-underground-parking-garage-with-cars-visible-2eWQJJ0CThw)
- [garage-entry.jpg](https://unsplash.com/photos/cars-parked-in-a-dimly-lit-underground-parking-garage-XNw1SyfHw9o)
- [parking-open.jpg](https://unsplash.com/photos/aerial-view-of-a-parking-lot-filled-with-cars-9Be9zl05K1k)

</details>
