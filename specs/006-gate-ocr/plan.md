# 006 · Kế hoạch kỹ thuật

[Đặc tả](spec.md) · [Task](tasks.md) · [Kiến trúc](../architecture.md)

## Phạm vi và phụ thuộc

Dùng sức chứa 001, mã 002, quyền 003, trạng thái 004, ô 007 và phí 008.

[`Views/Staff/_Gate.cshtml`](../../Views/Staff/_Gate.cshtml) · [`wwwroot/js/plate.js`](../../wwwroot/js/plate.js) · [`Controllers/StaffController.cs`](../../Controllers/StaffController.cs) · [`Controllers/ApiController.cs`](../../Controllers/ApiController.cs) · [`Services/ParkingOperations.cs`](../../Services/ParkingOperations.cs)

## Thiết kế và dữ liệu

Ảnh xử lý tại máy khách. Lưu biển chuẩn hóa trong ParkingSessions. Chỉ khi có sự đồng ý, lưu ảnh vào GatePhotos và xóa lúc ra. Ghi lý do chỉnh sửa và tác nhân, không đưa ảnh vào nhật ký. API cổng là đường tích hợp riêng có khóa.

Nhập ảnh hoặc bật webcam theo thao tác chủ động, chụp và đọc, kiểm tra lại, đối chiếu biển và thực hiện lệnh cổng. Lệnh đến không được làm mất ảnh. Khách vãng lai có thể bỏ trống SĐT và vẫn phải còn suất.

## Thứ tự triển khai

1. **US1** · Kiểm tra vòng đời camera và trạng thái lỗi ở wwwroot/js/plate.js, Views/Staff/_Gate.cshtml, lưu lý do tại Controllers/StaffController.cs.
2. **US2** · Đồng bộ kiểm tra của Controllers/ApiController.cs và Controllers/StaffController.cs qua Services/ParkingOperations.cs.

## Kiểm tra nguyên tắc và phát hành

Khi camera ngắt, dừng luồng và giữ phương án thủ công. Trường hợp không chắc xe đã qua cổng chuyển 012.

Không có lượt tự mở do OCR. Mọi lần thay kết quả đọc đều có giải trình. Báo cáo OCR phân biệt đúng, sai và không đọc được.

Chỉ ô tô. Webcam thật và ngưỡng chính xác cần đo. Không đưa điều khiển thiết bị vật lý vào phạm vi này.

Đối chiếu [nguyên tắc](../../.specify/memory/constitution.md) và [cấu trúc SQL hiện hành](../database.md). Chạy các ca của 006 trong [bộ kiểm thử](../testing.md) trên dữ liệu tách biệt. Nếu thay đổi lược đồ, thực hiện quy trình sao lưu và khôi phục trong [kiến trúc](../architecture.md) trước khi cập nhật Local.
