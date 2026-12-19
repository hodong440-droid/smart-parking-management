# SmartParking

Website quản lý nhiều bãi ô tô bằng ASP.NET Core MVC, EF Core và SQL Server. [Kiến trúc](sprints/03.md) · [Dữ liệu](sprints/ERD.md).

## Chạy trên máy phát triển

Dùng .NET SDK 10.0.405, SQL Server và dotnet-ef 10.0.8. Chạy PowerShell từ thư mục có `SmartParking.csproj`. Cấu hình riêng trong `appsettings.Development.json` đã được Git bỏ qua. Nếu máy đã có cấu hình, kiểm tra tên database trước khi chạy migration. Có thể dùng biến môi trường như ví dụ dưới đây trong cửa sổ PowerShell hiện tại.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=SmartParking_Demo;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true'
dotnet restore
dotnet ef database update
dotnet watch --non-interactive run --launch-profile http
```

Mở [trang chủ](http://localhost:5075). Nhấn Ctrl+C tại terminal đã chạy lệnh để dừng. Ứng dụng không tự cập nhật cấu trúc, tạo bãi hoặc nạp lại tài khoản khi khởi động.

Với một database thử hoàn toàn trống đã chạy migration, có thể chạy `dotnet run --launch-profile http -- --seed-demo` một lần trước khi bật watch. Trước khi chạy lệnh seed, đặt biến môi trường `SMARTPARKING_SEED_ADMIN` bằng mật khẩu riêng từ 8 đến 128 ký tự. Xóa biến khỏi phiên PowerShell sau khi nạp. Đăng nhập bằng `admin@smartparking.vn`, cấp lại mật khẩu chủ trong chi tiết từng bãi. Chủ bãi cấp lại cho nhân viên trong mục Nhân viên. Các tài khoản mẫu ngoài admin được tạo với mật khẩu ngẫu nhiên. Dùng database thử riêng cho diễn tập.

Tài khoản đã có giữ mật khẩu cũ và được nâng cấp định dạng khi đăng nhập thành công. Nên đổi mật khẩu mẫu trong Hồ sơ. Quản trị viên và chủ bãi xem [nhật ký](http://localhost:5075/Audit) theo quyền.

## Giao diện theo vai trò

| Đường dẫn | Nội dung chính |
|---|---|
| `/` | Tìm bãi, bản đồ, đặt chỗ, tra mã và phí |
| `/Account/Login` | Đăng nhập nội bộ, chuyển theo quyền của tài khoản |
| `/Owner` | Doanh thu, hoạt động bãi, nhân viên và gói dịch vụ |
| `/Staff` | Tiếp nhận xe, kiểm tra ô, lượt gửi và camera |
| `/Admin` | Thống kê hệ thống, duyệt bãi, tài khoản, gói và nhật ký |

Trang công khai dùng `_PublicNav`. Trang đăng nhập có bố cục độc lập. Các trang nội bộ dùng `_DashboardNav` với danh sách mục theo vai trò, bao gồm hồ sơ và đăng xuất. Trên điện thoại, mở menu từ góc trái. Quyền truy cập được kiểm tra ở máy chủ.

## Kịch bản demo

1. Khách đặt trước chọn **Lộ trình mẫu**, tìm Vincom Vinh, giữ suất bằng biển và OTP thử. **Suất đã đặt** chỉ khôi phục suất chưa dùng. Sau khi lấy OTP, chờ 30 giây trước khi yêu cầu mã khác cho cùng số.
2. Tại cổng, nhân viên bãi tương ứng kiểm tra biển từ ảnh, webcam hoặc nhập tay. Xác nhận xe vào, hệ thống tự khớp suất. Với khách vãng lai, chỉ nhập số nếu khách muốn tra phí trên web. Ảnh cần sự đồng ý để lưu tạm đến khi xe ra.
3. Khách có số đã liên kết mở **Tra phí và thanh toán**, nhập biển, số và OTP mới. Có thể xem ô và thanh toán mô phỏng khi có phí. Đóng cửa sổ để kết thúc quyền xem.
4. Nhân viên chọn **Kiểm tra xe ra**. Nếu có phí, kiểm tra khoản đã nhận trước khi ghi thu tại cổng. Kiểm tra lại biển, ảnh nếu có và xe thực tế, rồi xác nhận ra. Chỉ lúc này sức chứa mới tăng.
5. Chủ bãi chỉnh sức chứa bãi thường, vị trí cổng hoặc cấu hình sơ đồ trong **Bãi đỗ & Hạ tầng**. Chỉ chuyển từ cổng mẫu sang định vị sau khi xác thực tọa độ. Nền bản đồ, tìm địa chỉ và tính đường thật cần Internet. Sơ đồ nội bộ 2D/3D và OCR dùng thư viện cục bộ.

## Cấu hình khi triển khai

Ứng dụng dùng cho đồ án trên localhost. Không đưa tài khoản mẫu hoặc chế độ Development lên máy chủ công khai. Để tích hợp dịch vụ thật, thay `IOtpSender`, đặt khóa riêng ổn định `Security__PhoneKey`, cấu hình `Security__GateApiKey` và `Security__WebhookSecret` ngoài Git. Các API cổng và webhook từ chối khi thiếu khóa. Không dùng thanh toán mô phỏng để ghi nhận thu tiền thật.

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
