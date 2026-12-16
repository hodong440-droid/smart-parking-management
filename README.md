# Smart Parking Management System

**Hệ thống quản lý nhiều bãi đỗ ô tô** · Đồ án thực tập chuyên ngành Công nghệ thông tin
**Người thực hiện** · Hồ Sỹ Đông · [@hodong440-droid](https://github.com/hodong440-droid)

[Chi tiết công việc](MoTaCongViec.md) · [GitHub Issues](https://github.com/hodong440-droid/smart-parking-management/issues?q=is%3Aissue) · [Kiến trúc và dữ liệu](sprints/03.md)

## Bài toán

Tài xế muốn biết bãi nào còn chỗ, chi phí dự kiến và liệu có thể đến kịp trước khi hết hạn giữ suất. Ở cổng, nhân viên cần nhận đúng xe, đối chiếu lượt gửi và cho xe ra sau khi thanh toán. Chủ bãi cần quản lý sức chứa, giá và doanh thu của từng cơ sở.

| Người sử dụng | Phạm vi hệ thống hướng tới |
|---|---|
| Tài xế | Tìm bãi, so sánh giá, giữ một suất và tra cứu bằng số điện thoại đã xác minh. Khách vãng lai có thể gửi trực tiếp, không cần vé. |
| Nhân viên | Xác nhận biển số, nhận xe, gán hoặc đổi ô ở bãi có sơ đồ và xử lý xe ra. |
| Chủ bãi | Cấu hình bãi, phân công nhân viên, theo dõi lượt gửi và doanh thu. |
| Quản trị viên | Duyệt bãi, tạm dừng nhận mới, quản lý quyền và xem lịch sử thao tác. |

## Hồ sơ tuần 1–6 · 02/11–13/12/2026

| Sprint | Thời gian | Nội dung | Issue | Trạng thái |
|---|---|---|---|---|
| 1 | 02/11 - 08/11 | Khảo sát bài toán và phác thảo ERD | [Tài liệu 01](sprints/01.md) · [#1](https://github.com/hodong440-droid/smart-parking-management/issues/1) | Đã đóng |
| 2 | 09/11 - 15/11 | Chuẩn hóa tài liệu và quy trình giao việc | [Tài liệu 02](sprints/02.md) · [#2](https://github.com/hodong440-droid/smart-parking-management/issues/2) | Đã đóng |
| 3 | 16/11 - 22/11 | Phân tích yêu cầu và mô hình kiến trúc | [Tài liệu 03](sprints/03.md) · [#3](https://github.com/hodong440-droid/smart-parking-management/issues/3) | Đã đóng |
| 4 | 23/11 - 29/11 | Thiết kế quy tắc sức chứa và chuyển suất thành lượt | [Tài liệu 04](sprints/04.md) · [#4](https://github.com/hodong440-droid/smart-parking-management/issues/4) | Đã đóng |
| 5 | 30/11 - 06/12 | Thiết kế luồng tìm bãi trên bản đồ và giữ một suất | [Tài liệu 05](sprints/05.md) · [#5](https://github.com/hodong440-droid/smart-parking-management/issues/5) | Đã đóng |
| 6 | 07/12 - 13/12 | Đối chiếu bản MVC quản trị và vận hành cổng | [Tài liệu 06](sprints/06.md) · [#6](https://github.com/hodong440-droid/smart-parking-management/issues/6) | Đã đóng |

Hồ sơ được bổ sung ngày 16/12/2026 theo kế hoạch từng tuần. Các mốc này không xác nhận ngày hoàn thành lịch sử. Kho này chỉ công bố tài liệu. Trạng thái áp dụng cho phạm vi ghi trong từng Issue. Sprint 1 chỉ yêu cầu bản nháp ERD. Sprint 6 đối chiếu mã nền. Các Issue được lập lại theo tuần báo cáo, ngày tạo trên GitHub là ngày cập nhật hồ sơ.

## Công nghệ và giới hạn

Bản mã đối chiếu sử dụng C# trên .NET 10, ASP.NET Core MVC, Razor, JavaScript, Entity Framework Core và SQL Server. Định hướng tích hợp bản đồ Leaflet và nhận diện biển số trên trình duyệt bằng Tesseract.js. OTP và thanh toán thuộc phạm vi mô phỏng. Chưa có số liệu xác minh thực địa về camera, ô đỗ hoặc cổng.

## Cách theo dõi

Mở Issue theo mẫu, gán người phụ trách và liên kết đầu việc liên quan. Trước **14 giờ thứ Bảy** theo giờ Việt Nam, cập nhật kết quả, bằng chứng và khó khăn vào sheet của tuần. Chỉ đóng khi đạt phạm vi đã mô tả. Nếu còn việc, liên kết Issue tiếp theo và nêu rõ phần còn thiếu.
