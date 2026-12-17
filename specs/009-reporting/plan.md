# 009 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Đọc từ 001 và 008. Tách 010 khỏi tiền đỗ xe. Áp dụng phạm vi 003, 005.

[`Controllers/OwnerController.cs`](../../Controllers/OwnerController.cs) · [`Controllers/AdminController.cs`](../../Controllers/AdminController.cs) · [`Controllers/StaffController.cs`](../../Controllers/StaffController.cs) · [`Views/Owner/Index.cshtml`](../../Views/Owner/Index.cshtml) · [`Views/Admin/Index.cshtml`](../../Views/Admin/Index.cshtml)

## Thiết kế và dữ liệu

Đếm lượt theo CheckInAt, xe đang trong bãi theo PARKING và PAID, tiền theo từng PaymentTransactions.COMPLETED có PaidAt. Lọc [đầu kỳ, đầu kỳ sau) giờ Việt Nam. Giữ riêng các khoản chưa có chứng từ.

Tạo dịch vụ tổng hợp thống nhất. Lọc quyền trước khi nhóm theo bãi, ngày và ca. Tính toàn bộ dữ liệu phù hợp rồi phân trang chi tiết. Đối soát theo lượt trên toàn lịch sử, không so tổng lượt nhiều ngày với một ngày riêng.

## Thứ tự triển khai

1. **US1** · Dùng Services/Availability.cs và bổ sung dịch vụ tổng hợp dùng chung cho Controllers/OwnerController.cs và Controllers/AdminController.cs.
2. **US2** · Đổi truy vấn tiền ở Controllers/OwnerController.cs, Controllers/AdminController.cs và Controllers/StaffController.cs, liên kết danh sách trong Views/Owner/Billing.cshtml.

## Kiểm tra nguyên tắc và phát hành

Kỳ rỗng hiển thị 0 và điều kiện lọc. Giao dịch COMPLETED thiếu ngày trả phải được tách ra để kiểm tra. Không âm thầm gán vào ngày hiện tại.

Tổng các bãi cùng phạm vi, cùng kỳ và cùng nguồn khớp tổng chi tiết đến đồng. Không trùng khoản thu giữa các ca.

Báo cáo phục vụ đối soát mô phỏng. Xuất bảng tính và chia sẻ ra bên ngoài chưa được chốt.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 009 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.

## B02 · Thiết kế tra cứu

| Danh sách | Mốc lọc | Khóa trang | Số dòng |
|---|---|---|---:|
| Chủ bãi xem lượt | CheckInAt | sessionPage | 20 |
| Chủ bãi xem phí xe | PaidAt của giao dịch hoàn tất | page | 20 |
| Chủ bãi xem gia hạn | CreatedAt của chứng từ | renewalPage | 20 |
| Nhân viên xem lượt tại bãi được giao | Trạng thái và từ khóa | sessionPage | 20 |
| Quản trị xem gia hạn | Phạm vi bãi theo từ khóa và trạng thái gói | renewalPage | 15 |

[ReportPage](../../Services/ReportPage.cs) giới hạn số trang theo tổng dòng, dùng chung [thanh phân trang](../../Views/Shared/_ReportPager.cshtml). Truy vấn lọc quyền trước khi đếm và cộng, sắp xếp giảm dần theo thời điểm rồi ID, lấy một trang bằng Skip/Take. Tổng thu bao gồm mọi trang của kỳ. Từng lần tải đọc lại dữ liệu hiện hành, số liệu có thể thay đổi nếu có giao dịch mới giữa hai lần tải.

Khoảng ngày gồm cả hai ngày trên biểu mẫu và dùng cận trên loại trừ đầu ngày kế tiếp. Khoản đã thu hiển thị ở lịch sử là tổng cả lượt. Khi đối chiếu theo ngày phải dùng sổ thu. Khoản thiếu ngày thanh toán báo riêng. Kiểm tra lệch tiền trên toàn bộ lịch sử của bãi và đối chiếu hạn hiện tại với chứng từ mới nhất, không cắt theo kỳ.

## C01 · Chi phí báo cáo

Đếm toàn bộ lượt tại SQL, chỉ nhóm theo ngày trong khoảng từ đầu ngày cách đây sáu ngày đến trước ngày mai. Dùng các lượt đang đỗ và đã thanh toán chờ ra đã tải khi tính sức chứa. Với chứng từ hoàn tất, tổng hợp riêng tiền thiếu ngày trả, số tiền theo ca, tháng và toàn kỳ. Đối soát nối trái lượt xe với tổng chứng từ hợp lệ của từng lượt để phát hiện cả trường hợp thiếu chứng từ. Tách truy vấn sơ đồ và thiết bị theo bãi đang chọn. Xem [phương pháp đo và số liệu](performance.md).
