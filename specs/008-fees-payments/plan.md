# 008 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Phụ thuộc 002 và 006. Cung cấp số liệu cho 009. Tách dòng tiền gia hạn của 010.

[`Services/PricingService.cs`](../../Services/PricingService.cs) · [`Controllers/ApiController.cs`](../../Controllers/ApiController.cs) · [`Services/ParkingOperations.cs`](../../Services/ParkingOperations.cs) · [`Views/Owner/Billing.cshtml`](../../Views/Owner/Billing.cshtml) · [`tests/Rules/Program.cs`](../../tests/Rules/Program.cs)

## Thiết kế và dữ liệu

Đề xuất lưu phiên bản quy tắc và đơn giá, phút miễn, đơn vị, trần, hạn ra theo lượt khi xe vào. Lượt cũ giữ cách tính trước chuyển đổi. Không hồi tố lượt đã kết thúc. Giao dịch mới đánh dấu nguồn mô phỏng.

Lượt cũ đã đóng chỉ dùng để đối chiếu.

Chia theo chu kỳ 24 giờ liên tiếp từ lúc vào. Chỉ trừ miễn ở chu kỳ đầu, không âm. Với mỗi chu kỳ lấy số đơn vị làm tròn lên theo thời lượng chính xác nhân đơn giá, áp trần nếu có. Tổng còn thu bằng tổng phí trừ đã trả, tối thiểu 0. Trong hạn ra cho ra với 0 đồng. Báo giá đang hiệu lực giữ nguyên.

## Thứ tự triển khai

1. **US1** · Viết ca biên trước trong tests/Rules/Program.cs, bổ sung dữ liệu ở Models/Entities.cs rồi cập nhật Services/PricingService.cs và màn hình tra phí.
2. **US2** · Bổ sung phân loại nguồn và đối chiếu theo SessionId ở Controllers/ApiController.cs, Controllers/OwnerController.cs và Views/Owner/Billing.cshtml.

## Kiểm tra nguyên tắc và phát hành

Quá hạn ra chỉ thu chênh dương. Chưa giải quyết được chênh lệch thì ghi nhận để đối chiếu theo 012. Không tự xóa chứng từ, ghi thu thật hoặc sửa số lịch sử.

Tất cả ví dụ tính giá đạt đúng đến đồng. Tổng giao dịch thành công theo lượt khớp AmountPaid hoặc xuất hiện trong danh sách chênh.

D01 áp dụng cho lượt mới. D02 xác định thanh toán mô phỏng có đối soát.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 008 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
