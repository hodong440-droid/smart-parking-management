# Kế hoạch thực tập chuyên ngành · SmartParking

[Trang dự án](README.md) · [Mô tả công việc tuần 1–6](MoTaCongViec.md) · [Danh sách Issue](https://github.com/hodong440-droid/smart-parking-management/issues)

**Sinh viên thực hiện** · Hồ Sỹ Đông

**Mục tiêu** · Xây dựng hệ thống quản lý nhiều bãi đỗ ô tô, từ tìm bãi và giữ chỗ đến vận hành cổng, thu phí và đối soát.

## Tiến độ theo tuần

Các mốc dưới đây là lịch phân công. Báo cáo tuần 1–6 được tổng hợp hồi cứu. Kết quả và thời điểm thực hiện được ghi theo từng Issue.

| Tuần | Thời gian | Công việc | Kết quả cần đạt |
|---|---|---|---|
| [1](sprints/01.md) | 02–08/11 | Khảo sát nghiệp vụ, phân biệt xe và lượt gửi | Mô hình dữ liệu ban đầu |
| [2](sprints/02.md) | 09–15/11 | Chuẩn hóa yêu cầu và giao việc | Mẫu Issue và quy trình báo cáo |
| [3](sprints/03.md) | 16–22/11 | Phân tích vai trò và kiến trúc | Sơ đồ các thành phần hệ thống |
| [4](sprints/04.md) | 23–29/11 | Thiết kế quy tắc sức chứa | Chuyển suất giữ thành lượt gửi đúng một lần |
| [5](sprints/05.md) | 30/11–06/12 | Thiết kế tìm bãi và giữ suất | Tra cứu trên bản đồ, xác minh và giữ một suất |
| [6](sprints/06.md) | 07–13/12 | Đối chiếu ứng dụng MVC với yêu cầu | Xác định các màn hình và dịch vụ xử lý tại cổng |
| 7 | 14–20/12 | [Công bố mã nguồn](https://github.com/hodong440-droid/smart-parking-management/issues/7), [bản đồ](https://github.com/hodong440-droid/smart-parking-management/issues/8), [xử lý suất quá hạn](https://github.com/hodong440-droid/smart-parking-management/issues/12), [gia hạn](https://github.com/hodong440-droid/smart-parking-management/issues/13) và [hạn gói](https://github.com/hodong440-droid/smart-parking-management/issues/14) | Đúng bãi, đúng hạn, vẫn tìm được bãi khi dịch vụ bản đồ gián đoạn |
| 8 | 21–27/12 | [Gia hạn](https://github.com/hodong440-droid/smart-parking-management/issues/18), [đối soát](https://github.com/hodong440-droid/smart-parking-management/issues/19), [giao diện](https://github.com/hodong440-droid/smart-parking-management/issues/20), [hiệu năng](https://github.com/hodong440-droid/smart-parking-management/issues/21) và [nghiệm thu](https://github.com/hodong440-droid/smart-parking-management/issues/9) | Đối chiếu số chỗ, lịch sử lượt và doanh thu trong bản demo |
| 9 | 28/12–03/01 | [Đóng gói và diễn tập](https://github.com/hodong440-droid/smart-parking-management/issues/10) | Hoàn thiện hồ sơ kỹ thuật, video và phiên bản bàn giao |

## Phạm vi bàn giao

Bản demo hỗ trợ bãi thường và bãi có sơ đồ. Khách vãng lai có thể gửi xe không vé. Tra cứu trực tuyến yêu cầu số điện thoại đã xác minh. Nhân viên xác nhận biển trước khi ghi nhận xe vào hoặc ra. OTP, thanh toán và gia hạn đang mô phỏng.

Đợt nghiệm thu ngày 17/12 ghi nhận 50/53 ca đạt trong phạm vi demo. Ba ca về định vị và nhận diện biển số cần [dữ liệu thực địa](https://github.com/hodong440-droid/smart-parking-management/issues/11).

<a id="mo-rong"></a>
## Hạng mục mở rộng

| Issue | Kết quả dự kiến |
|---|---|
| [Camera tại cổng](https://github.com/hodong440-droid/smart-parking-management/issues/25) | Nhận diện theo phiên webcam, lọc trùng, cảnh báo khi biển vào và ra khác nhau, lưu lịch sử xác nhận |
| [So sánh bãi](https://github.com/hodong440-droid/smart-parking-management/issues/15) | So sánh phí và thời gian di chuyển, gợi ý bãi thay thế khi hết chỗ |
| [Điều hành nhiều bãi](https://github.com/hodong440-droid/smart-parking-management/issues/16) | Tổng hợp tình trạng bãi, cảnh báo và thống kê giờ cao điểm |
| [Mô phỏng vận hành](https://github.com/hodong440-droid/smart-parking-management/issues/17) | Diễn tập tình huống hết suất, tạm khóa bãi và khôi phục kết nối |

Các hạng mục mở rộng chưa chốt lịch bàn giao. Chỉ đưa chức năng đã nghiệm thu vào phiên bản trình diễn.
