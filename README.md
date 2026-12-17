# Smart Parking Management System

**Hệ thống quản lý nhiều bãi đỗ ô tô** · Đồ án thực tập chuyên ngành Công nghệ thông tin
**Người thực hiện** · Hồ Sỹ Đông · [@hodong440-droid](https://github.com/hodong440-droid)

[Hướng dẫn chạy](HUONG_DAN.md) · [Công việc Sprint 1–6](MoTaCongViec.md) · [Kế hoạch bàn giao](PROJECT_PLAN.md) · [Ba đợt mở rộng](PROJECT_PLAN.md#mo-rong) · [GitHub Issues](https://github.com/hodong440-droid/smart-parking-management/issues?q=is%3Aissue)

## Bài toán

Tài xế muốn biết bãi nào còn chỗ, chi phí dự kiến và liệu có thể đến kịp trước khi hết hạn giữ suất. Ở cổng, nhân viên cần nhận đúng xe, đối chiếu lượt gửi và cho xe ra sau khi thanh toán. Chủ bãi cần quản lý sức chứa, giá và doanh thu của từng cơ sở.

| Người sử dụng | Phạm vi hệ thống hướng tới |
|---|---|
| Tài xế | Tìm bãi, so sánh giá, giữ một suất và tra cứu bằng số điện thoại đã xác minh. Khách vãng lai có thể gửi trực tiếp, không cần vé. |
| Nhân viên | Xác nhận biển số, nhận xe, gán hoặc đổi ô ở bãi có sơ đồ và xử lý xe ra. |
| Chủ bãi | Cấu hình bãi, phân công nhân viên, theo dõi lượt gửi và doanh thu. |
| Quản trị viên | Duyệt bãi, tạm dừng nhận mới, quản lý quyền và xem lịch sử thao tác. |

## Chạy thử và kiểm tra

Chạy `node tests/check.cjs` tại thư mục gốc để [kiểm tra nhanh](specs/testing.md#c02) như trên GitHub Actions. Dùng Node.js 24.15.0 và .NET SDK 10.0.405.

Mở [SmartParking.csproj](SmartParking.csproj) bằng SDK trên. Cấu hình SQL Server riêng và chạy migration theo [hướng dẫn](HUONG_DAN.md). Chuỗi kết nối trong Git được để trống.

- [Kiến trúc](sprints/03.md) · [ERD và dữ liệu](specs/database.md) · [Đặc tả 12 tính năng](specs/README.md)
- [Bảng nghiệm thu](specs/acceptance-register.md) · [Phép đo và giới hạn](specs/phase-b.md)

## Công nghệ và giới hạn

Bản mã đối chiếu sử dụng C# trên .NET 10, ASP.NET Core MVC, Razor, JavaScript, Entity Framework Core và SQL Server. Ứng dụng tích hợp Leaflet và đọc biển số trên trình duyệt bằng Tesseract.js. OTP và thanh toán thuộc phạm vi mô phỏng. Chưa có số liệu xác minh thực địa về camera, ô đỗ hoặc cổng.

## Nguồn và ghi công

Phát triển từ [SmartParking của flvohuy-a11y](https://github.com/flvohuy-a11y/SmartParking/tree/0f923b77a4eeb73a0b7f4c917f7f18e45800bb7e), tác giả bản nền **SmartParking Dev**. Hồ Sỹ Đông thực hiện phần mở rộng đồ án. Kho này nhập bản mã tại mốc nội bộ eda1255, không sao chép lịch sử Git của kho nền. Các mã commit cũ trong hồ sơ kỹ thuật tham chiếu môi trường phát triển ban đầu.

[Ảnh minh họa và nguồn](specs/photo-credits.md) · [Thư viện và giấy phép đi kèm](wwwroot/lib)
