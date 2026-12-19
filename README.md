# Smart Parking Management System

**Hệ thống quản lý nhiều bãi đỗ ô tô** · Đồ án thực tập chuyên ngành Công nghệ thông tin
**Người thực hiện** · Hồ Sỹ Đông · [@hodong440-droid](https://github.com/hodong440-droid)

[Hướng dẫn chạy](HUONG_DAN.md) · [Công việc Sprint 1–6](MoTaCongViec.md) · [Kế hoạch bàn giao](PROJECT_PLAN.md) · [GitHub Issues](https://github.com/hodong440-droid/smart-parking-management/issues?q=is%3Aissue)

## Bài toán

Tài xế muốn biết bãi nào còn chỗ, chi phí dự kiến và liệu có thể đến kịp trước khi hết hạn giữ suất. Ở cổng, nhân viên cần nhận đúng xe, đối chiếu lượt gửi và cho xe ra sau khi thanh toán. Chủ bãi cần quản lý sức chứa, giá và doanh thu của từng cơ sở.

| Người sử dụng | Phạm vi hệ thống hướng tới |
|---|---|
| Tài xế | Tìm bãi, so sánh giá, giữ một suất và tra cứu bằng số điện thoại đã xác minh. Khách vãng lai có thể gửi trực tiếp, không cần vé. |
| Nhân viên | Xác nhận biển số, nhận xe, gán hoặc đổi ô ở bãi có sơ đồ và xử lý xe ra. |
| Chủ bãi | Cấu hình bãi, phân công nhân viên, theo dõi lượt gửi và doanh thu. |
| Quản trị viên | Duyệt bãi, tạm dừng nhận mới, quản lý quyền và xem lịch sử thao tác. |

## Cài đặt và tài liệu

Dùng .NET SDK 10.0.405 và SQL Server. Làm theo [hướng dẫn cài đặt](HUONG_DAN.md) để tạo cơ sở dữ liệu và khởi động ứng dụng tại [localhost:5075](http://localhost:5075).

[Kiến trúc MVC](sprints/03.md) · [Sơ đồ quan hệ và từ điển dữ liệu](sprints/ERD.md) · [Kế hoạch thực tập](PROJECT_PLAN.md)

## Công nghệ và giới hạn

Bản mã đối chiếu sử dụng C# trên .NET 10, ASP.NET Core MVC, Razor, JavaScript, Entity Framework Core và SQL Server. Ứng dụng tích hợp Leaflet và đọc biển số trên trình duyệt bằng Tesseract.js. OTP và thanh toán thuộc phạm vi mô phỏng. Chưa có số liệu xác minh thực địa về camera, ô đỗ hoặc cổng.

## Nguồn và ghi công

Phát triển từ [SmartParking của flvohuy-a11y](https://github.com/flvohuy-a11y/SmartParking/tree/0f923b77a4eeb73a0b7f4c917f7f18e45800bb7e), tác giả bản nền **SmartParking Dev**. Hồ Sỹ Đông thực hiện phần mở rộng đồ án.

[Thư viện và giấy phép đi kèm](wwwroot/lib)

### Ảnh minh họa

Ảnh công khai trên Unsplash theo [giấy phép Unsplash](https://unsplash.com/license), tải ngày 15/12/2026 và phục vụ từ wwwroot/images. Đây là hình minh họa, chưa phải ảnh khảo sát tại Vinh.

- [parking-aerial.jpg](https://unsplash.com/photos/an-aerial-view-of-a-parking-lot-with-cars-parked-in-it-FS0JHdxsQHc)
- [garage.jpg](https://unsplash.com/photos/empty-underground-parking-garage-with-cars-visible-2eWQJJ0CThw)
- [garage-entry.jpg](https://unsplash.com/photos/cars-parked-in-a-dimly-lit-underground-parking-garage-XNw1SyfHw9o)
- [parking-open.jpg](https://unsplash.com/photos/aerial-view-of-a-parking-lot-filled-with-cars-9Be9zl05K1k)
