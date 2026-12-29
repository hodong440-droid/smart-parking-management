# Từ điển dữ liệu SmartParking

[Ma trận nghiệp vụ / dữ liệu / giao diện](../specs/d24-business-data-map.md) · [Kiến trúc](03.md) · [Mục lục](../README.md)

Đối chiếu trực tiếp SQL Server SmartParking_Local sau D24 (28/12/2026 23:16). **19 bảng nghiệp vụ, 225 cột, 27 khóa ngoại, 10 CHECK constraints**. `__EFMigrationsHistory` là bảng EF kỹ thuật (21 migration, mốc 20261228155319_D24GateOnlyDefaultsAndStatuses). Không đưa giá trị dữ liệu khách vào tài liệu.

## Quan hệ chính theo nghiệp vụ

```mermaid
erDiagram
    Users ||--o{ ParkingLots : owner
    ParkingLots ||--o{ ParkingSessions : lot
    Vehicles ||--o{ ParkingSessions : vehicle
    ParkingLots ||--o{ Reservations : booking
    ParkingSessions |o--o| Reservations : match
    ParkingSessions ||--o{ PaymentTransactions : payment
    ParkingSessions ||--o{ GateReadings : recognition
    ParkingSessions ||--o| GatePhotos : temporary_photo
    ParkingLots ||--o{ ParkingDevices : devices
    ParkingDevices ||--o| GateCameras : direction
    ParkingLots ||--o{ Incidents : issues
    ParkingLots ||--o{ CapacityPoints : capacity_history
    ParkingLots ||--o{ ServiceRenewals : service
    ServicePackages |o--o{ ParkingLots : package
    ParkingMapCells |o--o{ ParkingSessions : legacy_slot
    ParkingMapCells ||--o{ SlotCameraRois : legacy_roi
    ParkingMapCells ||--o{ SlotObservations : legacy_observation
```

Sơ đồ trên thể hiện các quan hệ trọng tâm; danh sách FK đầy đủ ở cuối. Các bảng và cột dưới đây lấy từ catalog SQL. NN: NOT NULL; NULL: tùy chọn; PK: khóa chính; FK: khóa ngoại. Các bảng ô/ROI/quan sát là phần lịch sử, không tham gia đếm suất ở bãi theo lượt.

## AlertReads

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `UserId` | int | NN · PK · FK Users.Id (CASCADE) | Tài khoản đã đọc |
| `ParkingLotId` | int | NN · PK · FK ParkingLots.Id (NO_ACTION) | Bãi phát sinh cảnh báo |
| `Kind` | nvarchar(16) | NN · PK | low, full, overdue hoặc mismatch |
| `Revision` | nvarchar(64) | NN | Dấu nhận diện nội dung đã đọc |
| `ReadUtc` | datetime2(7) | NN | Lần đánh dấu gần nhất |

## AuditEvents

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã sự kiện |
| `OccurredUtc` | datetime2(7) | NN | Thời điểm UTC |
| `CorrelationId` | uniqueidentifier | NN | Mã liên kết sự kiện |
| `ActorId` | int | NULL | Tài khoản thao tác |
| `ActorRole` | nvarchar(20) | NN | Vai trò khi ghi |
| `ParkingLotId` | int | NULL | Phạm vi bãi nếu có |
| `Action` | nvarchar(48) | NN | Loại thao tác |
| `TargetType` | nvarchar(32) | NN | Loại đối tượng |
| `TargetId` | bigint | NN | Mã đối tượng |
| `Reason` | nvarchar(160) | NN | Lý do do ứng dụng tạo |
| `Changes` | nvarchar(1000) | NN | Các thay đổi được phép ghi |
| `Result` | nvarchar(16) | NN | Kết quả đã lưu |

## CapacityPoints

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã mốc, dùng phân thứ tự khi trùng thời điểm |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi được ghi nhận |
| `EffectiveUtc` | datetime2(7) | NN | Thời điểm bắt đầu áp dụng |
| `Spaces` | int | NN | Sức chứa sử dụng được, bao gồm chỗ đang có xe |

## GateCameras

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `DeviceId` | int | NN · PK · FK ParkingDevices.Id (CASCADE) | Thiết bị camera được gắn hồ sơ cổng. |
| `GateCode` | nvarchar(32) | NN | Mã cổng khai báo. |
| `Direction` | nvarchar(8) | NN | IN hoặc OUT; hướng xử lý cổng. |

## GatePhotos

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `SessionId` | bigint | NN · PK · FK ParkingSessions.Id (CASCADE) | Một ảnh tùy chọn khi xe còn gửi |
| `Jpeg` | varbinary(max) | NN | Ảnh đã thu nhỏ, xóa khi xác nhận ra |

## GateReadings

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `SessionId` | bigint | NN · PK · FK ParkingSessions.Id (CASCADE) | Lượt gửi |
| `IsExit` | bit | NN · PK | 0 khi vào, 1 khi ra |
| `RequestId` | uniqueidentifier | NN | Chặn ghi lại cùng yêu cầu |
| `StaffId` | int | NULL | Mã nhân viên nếu có, không ràng buộc FK |
| `RecordedUtc` | datetime2(7) | NN | Thời điểm ghi nhận |
| `OcrPlate` | nvarchar(12) | NULL | Biển do bộ đọc trả về trước khi sửa |
| `ConfirmedPlate` | nvarchar(12) | NN | Biển đã xác nhận |
| `Confidence` | int | NULL | Điểm bộ đọc từ 0 đến 100 khi có, không phải độ chính xác đo được |
| `Reason` | nvarchar(140) | NULL | Lý do sửa kết quả đọc |

## Incidents

OPEN/IN_PROGRESS/RESOLVED.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Khóa chính |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi liên quan |
| `Kind` | nvarchar(32) | NN | Loại sự cố |
| `TargetType` | nvarchar(32) | NN | Loại đối tượng |
| `TargetId` | bigint | NN | Mã đối tượng |
| `Status` | nvarchar(16) | NN | OPEN, IN_PROGRESS hoặc RESOLVED |
| `Version` | uniqueidentifier | NN · DEFAULT `(newid())` | Phiên bản để chặn kết luận trùng |
| `Summary` | nvarchar(200) | NN | Mô tả sự cố |
| `ClaimedById` | int | NULL | Người tiếp nhận |
| `ResolvedById` | int | NULL | Người kết luận |
| `Resolution` | nvarchar(32) | NULL | Mã kết quả |
| `Conclusion` | nvarchar(200) | NULL | Nội dung kết luận |
| `CreatedUtc` | datetime2(7) | NN | Thời gian tạo |
| `UpdatedUtc` | datetime2(7) | NULL | Thời gian sửa |
| `ResolvedUtc` | datetime2(7) | NULL | Lúc kết luận |

## ParkingDevices

ONLINE/OFFLINE/MAINTENANCE = trạng thái khai báo thiết bị, barie mô phỏng theo AutoGate.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | int | NN · PK · IDENTITY | Mã thiết bị |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (CASCADE) | Bãi lắp đặt |
| `Name` | nvarchar(120) | NN | Tên hiển thị |
| `DeviceType` | nvarchar(30) | NN | CAMERA_ANPR, BARRIER hoặc SENSOR |
| `Location` | nvarchar(100) | NN | Vị trí lắp đặt |
| `Status` | nvarchar(20) | NN | Trạng thái khai báo ONLINE/OFFLINE/MAINTENANCE, không phải barie mở/đóng. |
| `LastCheckedAt` | datetime2(7) | NN | Lần cập nhật kiểm tra gần nhất |
| `StreamUrl` | nvarchar(500) | NULL | URL nguồn ảnh khai báo tùy chọn; không nghiệm thu camera IP thật. |

## ParkingLots

PENDING/APPROVED/REJECTED/SUSPENDED; trạng thái sức chứa và giờ đóng suy ra từ dữ liệu.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | int | NN · PK · IDENTITY | Mã bãi |
| `OwnerId` | int | NN · FK Users.Id (NO_ACTION) | Người sở hữu, ứng dụng kiểm tra vai trò OWNER |
| `Name` | nvarchar(150) | NN | Tên công khai |
| `Address` | nvarchar(250) | NN | Địa chỉ |
| `OpenHours` | nvarchar(100) | NN | 24/7 hoặc khung giờ mở cửa |
| `Status` | nvarchar(20) | NN | PENDING, APPROVED, REJECTED, SUSPENDED |
| `GraceMinutes` | int | NN | 0 cho bãi tạo/cập nhật theo D23; lịch sử đọc snapshot của lượt. |
| `UnitMinutes` | int | NN | 60 phút mỗi đơn vị phí; không thay đổi đơn vị của lượt cũ. |
| `PricePerUnit` | decimal(18,2) | NN | Đồng trên một đơn vị |
| `MaxDailyPrice` | decimal(18,2) | NULL | Trần đồng trong 24 giờ, trống nếu không giới hạn |
| `ExitWindowMinutes` | int | NN | Phút được ra sau khi trả |
| `StaleSessionHours` | int | NN | Số giờ trước khi cảnh báo lượt lâu |
| `CreatedAt` | datetime2(7) | NN | Thời điểm tạo |
| `MapCols` | int | NN · DEFAULT `((0))` | Kích thước sơ đồ cũ, chỉ giữ lịch sử. |
| `MapRows` | int | NN · DEFAULT `((0))` | Kích thước sơ đồ cũ, chỉ giữ lịch sử. |
| `BankAccountName` | nvarchar(120) | NULL | Cấu hình ngân hàng legacy, không dùng thanh toán thật trong đồ án. |
| `BankAccountNumber` | nvarchar(40) | NULL | Cấu hình legacy riêng tư; không công bố. |
| `BankName` | nvarchar(80) | NULL | Cấu hình legacy, không tích hợp tiền thật. |
| `ServicePlanExpiresAt` | datetime2(7) | NN · DEFAULT `('0001-01-01T00:00:00.0000000')` | Hạn dùng gói |
| `ServicePlanName` | nvarchar(100) | NN · DEFAULT `(N'')` | Tên gói lưu tại bãi |
| `ServicePackageId` | int | NULL · FK ServicePackages.PackageId (SET_NULL) | Gói liên kết nếu có |
| `Capacity` | int | NULL | Sức chứa kinh doanh quản lý theo lượt. Không lưu số chỗ còn trống riêng. |
| `DemoLocation` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Cổng thuộc bãi mô phỏng |
| `GateLatitude` | float | NULL | Vĩ độ cổng theo độ |
| `GateLongitude` | float | NULL | Kinh độ cổng theo độ |
| `UsesMap` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Mặc định 0: quản lý theo tổng lượt; 1 chỉ tương thích mô hình sơ đồ cũ. |
| `StatusReason` | nvarchar(200) | NULL | Lý do trạng thái gần nhất |
| `GateVerifiedUtc` | datetime2(7) | NULL | Thời điểm chủ bãi xác nhận tọa độ thực địa, độc lập với chế độ mô phỏng |
| `AiSlotMonitoringEnabled` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Legacy, tất cả bãi Local đang tắt tính năng giám sát ô. |
| `OutdoorSingleLevel` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Nhãn hình học cũ, không quyết định vị trí ô trong D17/D24. |

## ParkingMapCells

Legacy, không dùng trạng thái ô trong bãi D17/D24.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã ô lưới |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (CASCADE) | Bãi chứa ô |
| `Row` | int | NN | Hàng từ 0 |
| `Col` | int | NN | Cột từ 0 |
| `CellType` | nvarchar(20) | NN | EMPTY, ROAD, SLOT, ENTRANCE, EXIT, WALL, RAMP_UP hoặc RAMP_DOWN |
| `SlotCode` | nvarchar(20) | NULL | Mã ô đỗ trên sơ đồ |
| `Zone` | nvarchar(50) | NULL | Khu vực |
| `Status` | nvarchar(20) | NN | AVAILABLE, OCCUPIED hoặc MAINTENANCE, cần đối chiếu lượt |
| `Floor` | int | NN · DEFAULT `((0))` | Tầng từ 1 |

## ParkingSessions

PARKING/PAID/COMPLETED/EXPIRED/CANCELLED; PAID vẫn chiếm suất tới lúc ra.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã lượt nội bộ |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi đã nhận xe |
| `LicensePlateNormalized` | nvarchar(20) | NN · FK Vehicles.Plate (NO_ACTION) | Biển liền, viết hoa, thuộc khóa ngoại ghép với VehicleId |
| `Status` | nvarchar(20) | NN | PARKING, PAID, COMPLETED và trạng thái cũ EXPIRED, CANCELLED |
| `CheckInAt` | datetime2(7) | NN | Thời điểm vào |
| `PaidAt` | datetime2(7) | NULL | Lần trả gần nhất |
| `CheckOutAt` | datetime2(7) | NULL | Thời điểm thực sự ra |
| `AmountDue` | decimal(18,2) | NN | Số tiền lưu tại lần cập nhật, có thể khác phí tính lại |
| `AmountPaid` | decimal(18,2) | NN | Tổng đã trả theo lượt, đồng |
| `QuotedAmount` | decimal(18,2) | NULL | Báo giá hiện hành, đồng |
| `QuoteExpiresAt` | datetime2(7) | NULL | Hạn báo giá |
| `EntryImageUrl` | nvarchar(500) | NULL | Tham chiếu ảnh vào nếu có |
| `ExitImageUrl` | nvarchar(500) | NULL | Tham chiếu ảnh ra nếu có |
| `Note` | nvarchar(500) | NULL | Ghi chú nghiệp vụ và lý do sửa OCR |
| `CreatedAt` | datetime2(7) | NN | Thời điểm tạo |
| `UpdatedAt` | datetime2(7) | NN | Lần cập nhật gần nhất |
| `NeedsReview` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Cảnh báo cần đối chiếu |
| `SlotId` | bigint | NULL · FK ParkingMapCells.Id (NO_ACTION) | Liên kết ô mô hình cũ; không tham gia tính suất cho bãi theo lượt, được giải phóng khi xe ra. |
| `Ticket` | uniqueidentifier | NN · DEFAULT `(newid())` | Mã nội bộ cũ, không cấp quyền tra cứu |
| `VehicleId` | bigint | NN · FK Vehicles.Id (NO_ACTION) | Mã xe dùng lại giữa các lượt |
| `PhoneKey` | nvarchar(64) | NULL | HMAC của SĐT cho riêng lượt này, trống nếu chỉ thu tại cổng |
| `AppliedExitWindowMinutes` | int | NULL | Hạn ra sau khi trả tiền |
| `AppliedGraceMinutes` | int | NULL | Số phút miễn lúc vào |
| `AppliedMaxDailyPrice` | decimal(18,2) | NULL | Trần mỗi 24 giờ lúc vào, trống nếu không giới hạn |
| `AppliedPricePerUnit` | decimal(18,2) | NULL | Đơn giá lúc vào |
| `AppliedUnitMinutes` | int | NULL | Phút mỗi đơn vị tính lúc vào |
| `PricingVersion` | int | NN · DEFAULT `((0))` | 0 cho lượt cũ, 1 cho D01 |
| `SlotCameraId` | int | NULL | ID camera xác nhận ô lịch sử. |
| `SlotConfidence` | float | NULL | Độ tin cậy xác nhận ô lịch sử. |
| `SlotObservedUtc` | datetime2(7) | NULL | Thời điểm quan sát ô legacy, UTC. |
| `SlotSource` | nvarchar(20) | NULL | Nguồn xác nhận ô lịch sử. |

## PaymentTransactions

PENDING/COMPLETED/FAILED; thanh toán mô phỏng.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã giao dịch |
| `SessionId` | bigint | NN · FK ParkingSessions.Id (CASCADE) | Lượt gửi liên quan |
| `PaymentRef` | nvarchar(50) | NN | Tham chiếu chống ghi nhận lặp |
| `Amount` | decimal(18,2) | NN | Số tiền bằng đồng |
| `Status` | nvarchar(20) | NN | PENDING, COMPLETED hoặc FAILED |
| `CreatedAt` | datetime2(7) | NN | Thời điểm lập |
| `PaidAt` | datetime2(7) | NULL | Thời điểm ghi nhận thu |
| `CollectedById` | int | NULL | Mã nhân viên xác nhận tại cổng |
| `Method` | nvarchar(20) | NULL | CASH, TRANSFER hoặc ONLINE, dữ liệu cũ có thể trống |
| `IsSimulated` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Giao dịch mô phỏng |

## Reservations

HELD/ARRIVED/USED/EXPIRED/CANCELLED; cọc HELD/APPLIED/REFUNDED/FORFEITED hoặc NULL cũ.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã nội bộ |
| `Code` | uniqueidentifier | NN | Mã đặt của khách |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi được giữ |
| `PhoneKey` | nvarchar(64) | NN | HMAC của số đã chuẩn hóa |
| `Plate` | nvarchar(20) | NN | Biển chuẩn hóa |
| `Status` | nvarchar(12) | NN | HELD, ARRIVED, USED, EXPIRED, CANCELLED |
| `CreatedUtc` | datetime2(7) | NN | Thời điểm tạo UTC |
| `ExpiresUtc` | datetime2(7) | NN | Thời điểm hết hạn giữ phiếu; phiếu cọc mới 30 phút sau xác nhận. |
| `ArrivedUtc` | datetime2(7) | NULL | Lúc ghi nhận đến UTC |
| `DistanceMeters` | int | NN | Quãng đường lái xe tính bằng mét |
| `TravelSeconds` | int | NN | Thời gian lái xe tính bằng giây |
| `IsDemo` | bit | NN | Lộ trình mô phỏng |
| `SessionId` | bigint | NULL · FK ParkingSessions.Id (NO_ACTION) | Lượt được tạo khi nhận xe |
| `RequestId` | uniqueidentifier | NN · DEFAULT `(newid())` | Định danh yêu cầu gửi lặp |
| `ResolutionReason` | nvarchar(160) | NULL | Lý do xử lý suất |
| `ResolvedById` | int | NULL | Người kết luận |
| `ResolvedUtc` | datetime2(7) | NULL | Lúc kết luận |
| `DepositAmount` | decimal(18,2) | NN · DEFAULT `((0.0))` | Cọc mô phỏng tại lúc giữ; 10.000đ cho phiếu mới. |
| `DepositCredit` | decimal(18,2) | NN · DEFAULT `((0.0))` | Cọc đã được đối trừ vào phí. |
| `DepositPaidUtc` | datetime2(7) | NULL | Thời điểm xác nhận cọc UTC. |
| `DepositRefund` | decimal(18,2) | NN · DEFAULT `((0.0))` | Khoản hoàn cọc mô phỏng. |
| `DepositResolvedUtc` | datetime2(7) | NULL | Thời điểm xử lý cọc UTC. |
| `DepositStatus` | nvarchar(12) | NULL | HELD/APPLIED/REFUNDED/FORFEITED; NULL nếu phiếu lịch sử không cọc. |

## ServicePackages

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `PackageId` | int | NN · PK · IDENTITY | Mã gói |
| `PackageName` | nvarchar(120) | NN | Tên gói |
| `Description` | nvarchar(500) | NN | Nội dung giới thiệu |
| `Price` | decimal(18,2) | NN | Giá gói bằng đồng |
| `DurationDays` | int | NN | Độ dài kỳ, giá trị 30 hiện được xử lý theo tháng lịch |
| `MaxParkingLots` | int | NULL | Giới hạn số bãi |
| `MaxSlotsPerLot` | int | NULL | Giới hạn ô mỗi bãi |
| `MaxLanes` | int | NULL | Giới hạn làn camera |
| `MaxStaff` | int | NULL | Giới hạn nhân viên |
| `AllowAutoBarrier` | bit | NN | Cờ quyền lợi dự kiến legacy; không đại diện tích hợp phần cứng. |
| `AllowSlotSensor` | bit | NN | Cờ tính năng cảm biến legacy, chưa triển khai. |
| `AllowExportReport` | bit | NN | Cờ xuất báo cáo legacy, không quảng cáo tính năng chưa triển khai. |
| `IsActive` | bit | NN | Gói được mở cho đăng ký |

## ServiceRenewals

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Khóa chính |
| `RequestId` | uniqueidentifier | NN | Khóa chống ghi trùng |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi liên quan |
| `PackageId` | int | NULL · FK ServicePackages.PackageId (SET_NULL) | Gói tại thời điểm ghi |
| `PackageName` | nvarchar(120) | NN | Tên gói lưu trên chứng từ |
| `UnitPrice` | decimal(18,2) | NN | Giá mỗi kỳ |
| `Periods` | int | NN | Số kỳ gia hạn |
| `Amount` | decimal(18,2) | NN | Tiền gia hạn, bằng 0 khi điều chỉnh |
| `PreviousExpiresAt` | datetime2(7) | NN | Hạn trước |
| `NewExpiresAt` | datetime2(7) | NN | Hạn sau |
| `Source` | nvarchar(24) | NN | DEMO_RENEWAL hoặc ADMIN_ADJUST |
| `IsSimulated` | bit | NN | Giao dịch mô phỏng |
| `ActorId` | int | NN | Người thực hiện |
| `ActorRole` | nvarchar(20) | NN | Vai trò lúc thực hiện |
| `Reason` | nvarchar(200) | NULL | Lý do điều chỉnh |
| `CreatedAt` | datetime2(7) | NN | Thời gian lập chứng từ |

## SlotCameraRois

Legacy, 21 vùng vô hiệu hóa trong Local.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | int | NN · PK · IDENTITY | Mã vùng ảnh legacy. |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi sở hữu vùng nhận diện cũ. |
| `DeviceId` | int | NN · FK ParkingDevices.Id (NO_ACTION) | Camera trong bãi legacy. |
| `SlotId` | bigint | NN · FK ParkingMapCells.Id (NO_ACTION) | Ô trong sơ đồ legacy. |
| `X` | float | NN | Tọa độ X vùng ảnh chuẩn hóa. |
| `Y` | float | NN | Tọa độ Y vùng ảnh chuẩn hóa. |
| `Width` | float | NN | Chiều rộng vùng ảnh chuẩn hóa. |
| `Height` | float | NN | Chiều cao vùng ảnh chuẩn hóa. |
| `IsActive` | bit | NN | Vùng nhận diện đang bật; Local D17 đã tắt toàn bộ. |

## SlotObservations

Legacy, không dùng cho luồng cổng trong D17/D24.

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Mã quan sát mô hình cũ. |
| `EventId` | uniqueidentifier | NN | Mã sự kiện chống ghi lặp. |
| `ParkingLotId` | int | NN · FK ParkingLots.Id (NO_ACTION) | Bãi của sự kiện. |
| `DeviceId` | int | NN · FK ParkingDevices.Id (NO_ACTION) | Camera quan sát ô. |
| `SlotId` | bigint | NN · FK ParkingMapCells.Id (NO_ACTION) | Ô được quan sát. |
| `SessionId` | bigint | NULL · FK ParkingSessions.Id (NO_ACTION) | Lượt tương ứng nếu xác định được. |
| `PlateNormalized` | nvarchar(20) | NULL | Biển đã chuẩn hóa nếu có. |
| `Confidence` | float | NN | Điểm tin cậy nhận diện cũ. |
| `StableFrames` | int | NN | Số khung hình ổn định. |
| `ObservedUtc` | datetime2(7) | NN | Thời điểm quan sát UTC. |
| `Status` | nvarchar(30) | NN | Trạng thái đối chiếu legacy. |
| `Note` | nvarchar(250) | NULL | Ghi chú xử lý legacy. |
| `CreatedUtc` | datetime2(7) | NN | Thời điểm ghi nhận UTC. |

## Users

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | int | NN · PK · IDENTITY | Mã tài khoản |
| `Email` | nvarchar(150) | NN | Email đăng nhập duy nhất |
| `PasswordHash` | nvarchar(max) | NN | Giá trị băm mật khẩu, không hiển thị |
| `FullName` | nvarchar(120) | NN | Tên hiển thị |
| `Phone` | nvarchar(20) | NN | Số liên hệ |
| `Role` | nvarchar(20) | NN | ADMIN, OWNER hoặc STAFF |
| `IsActive` | bit | NN | Còn được sử dụng tài khoản |
| `ParkingLotId` | int | NULL · FK ParkingLots.Id (SET_NULL) | Bãi được phân công cho STAFF, khác với quan hệ sở hữu |
| `CreatedAt` | datetime2(7) | NN | Ngày tạo |
| `Shift` | nvarchar(50) | NULL | Nhãn ca hiện tại, không lưu lịch sử |
| `SessionVersion` | uniqueidentifier | NN · DEFAULT `(newid())` | Kiểm tra phiên và cập nhật đồng thời |

## Vehicles

| Cột | Kiểu SQL | Ràng buộc / mặc định | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK · IDENTITY | Số định danh xe |
| `Plate` | nvarchar(20) | NN | Biển ô tô viết liền, in hoa |

## Khóa ngoại đầy đủ

| Ràng buộc | Cột nguồn | Cột đích | Khi xóa |
|---|---|---|---|
| `FK_AlertReads_ParkingLots_ParkingLotId` | AlertReads.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_AlertReads_Users_UserId` | AlertReads.UserId | Users.Id | CASCADE |
| `FK_CapacityPoints_ParkingLots_ParkingLotId` | CapacityPoints.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_GateCameras_ParkingDevices_DeviceId` | GateCameras.DeviceId | ParkingDevices.Id | CASCADE |
| `FK_GatePhotos_ParkingSessions_SessionId` | GatePhotos.SessionId | ParkingSessions.Id | CASCADE |
| `FK_GateReadings_ParkingSessions_SessionId` | GateReadings.SessionId | ParkingSessions.Id | CASCADE |
| `FK_Incidents_ParkingLots_ParkingLotId` | Incidents.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_ParkingDevices_ParkingLots_ParkingLotId` | ParkingDevices.ParkingLotId | ParkingLots.Id | CASCADE |
| `FK_ParkingLots_ServicePackages_ServicePackageId` | ParkingLots.ServicePackageId | ServicePackages.PackageId | SET_NULL |
| `FK_ParkingLots_Users_OwnerId` | ParkingLots.OwnerId | Users.Id | NO_ACTION |
| `FK_ParkingMapCells_ParkingLots_ParkingLotId` | ParkingMapCells.ParkingLotId | ParkingLots.Id | CASCADE |
| `FK_ParkingSessions_ParkingLots_ParkingLotId` | ParkingSessions.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_ParkingSessions_ParkingMapCells_SlotId` | ParkingSessions.SlotId | ParkingMapCells.Id | NO_ACTION |
| `FK_ParkingSessions_Vehicles_VehicleId_LicensePlateNormalized` | ParkingSessions.VehicleId | Vehicles.Id | NO_ACTION |
| `FK_ParkingSessions_Vehicles_VehicleId_LicensePlateNormalized` | ParkingSessions.LicensePlateNormalized | Vehicles.Plate | NO_ACTION |
| `FK_PaymentTransactions_ParkingSessions_SessionId` | PaymentTransactions.SessionId | ParkingSessions.Id | CASCADE |
| `FK_Reservations_ParkingLots_ParkingLotId` | Reservations.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_Reservations_ParkingSessions_SessionId` | Reservations.SessionId | ParkingSessions.Id | NO_ACTION |
| `FK_ServiceRenewals_ParkingLots_ParkingLotId` | ServiceRenewals.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_ServiceRenewals_ServicePackages_PackageId` | ServiceRenewals.PackageId | ServicePackages.PackageId | SET_NULL |
| `FK_SlotCameraRois_ParkingDevices_DeviceId` | SlotCameraRois.DeviceId | ParkingDevices.Id | NO_ACTION |
| `FK_SlotCameraRois_ParkingLots_ParkingLotId` | SlotCameraRois.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_SlotCameraRois_ParkingMapCells_SlotId` | SlotCameraRois.SlotId | ParkingMapCells.Id | NO_ACTION |
| `FK_SlotObservations_ParkingDevices_DeviceId` | SlotObservations.DeviceId | ParkingDevices.Id | NO_ACTION |
| `FK_SlotObservations_ParkingLots_ParkingLotId` | SlotObservations.ParkingLotId | ParkingLots.Id | NO_ACTION |
| `FK_SlotObservations_ParkingMapCells_SlotId` | SlotObservations.SlotId | ParkingMapCells.Id | NO_ACTION |
| `FK_SlotObservations_ParkingSessions_SessionId` | SlotObservations.SessionId | ParkingSessions.Id | NO_ACTION |
| `FK_Users_ParkingLots_ParkingLotId` | Users.ParkingLotId | ParkingLots.Id | SET_NULL |

## Chỉ mục duy nhất (ngoài PK)

| Bảng | Chỉ mục | Cột | Điều kiện lọc |
|---|---|---|---|
| GateCameras | `IX_GateCameras_GateCode` | GateCode | `` |
| GateReadings | `IX_GateReadings_RequestId` | RequestId | `` |
| Incidents | `IX_Incidents_ParkingLotId_Kind_TargetType_TargetId` | ParkingLotId, Kind, TargetType, TargetId | `([Status] IN ('OPEN', 'IN_PROGRESS'))` |
| ParkingMapCells | `IX_ParkingMapCells_ParkingLotId_Floor_Row_Col` | ParkingLotId, Floor, Row, Col | `` |
| ParkingSessions | `IX_ParkingSessions_ParkingLotId_LicensePlateNormalized` | ParkingLotId, LicensePlateNormalized | `([Status] IN ('PARKING', 'PAID'))` |
| ParkingSessions | `IX_ParkingSessions_SlotId` | SlotId | `([SlotId] IS NOT NULL AND ([Status] IN ('PARKING', 'PAID')))` |
| ParkingSessions | `IX_ParkingSessions_Ticket` | Ticket | `` |
| PaymentTransactions | `IX_PaymentTransactions_PaymentRef` | PaymentRef | `` |
| Reservations | `IX_Reservations_Code` | Code | `` |
| Reservations | `IX_Reservations_PhoneKey` | PhoneKey | `([Status] IN ('HELD', 'ARRIVED'))` |
| Reservations | `IX_Reservations_Plate` | Plate | `([Status] IN ('HELD', 'ARRIVED'))` |
| Reservations | `IX_Reservations_RequestId` | RequestId | `` |
| Reservations | `IX_Reservations_SessionId` | SessionId | `([SessionId] IS NOT NULL)` |
| ServiceRenewals | `IX_ServiceRenewals_RequestId` | RequestId | `` |
| SlotCameraRois | `IX_SlotCameraRois_DeviceId_SlotId` | DeviceId, SlotId | `` |
| SlotObservations | `IX_SlotObservations_EventId` | EventId | `` |
| Users | `IX_Users_Email` | Email | `` |
| Vehicles | `AK_Vehicles_Id_Plate` | Id, Plate | `` |
| Vehicles | `IX_Vehicles_Plate` | Plate | `` |

## CHECK constraints

| Bảng | Ràng buộc | Điều kiện |
|---|---|---|
| GateCameras | `CK_GateCameras_Direction` | `([Direction]='OUT' OR [Direction]='IN')` |
| Incidents | `CK_Incidents_Status` | `(([Status]) collate Latin1_General_100_BIN2='RESOLVED' OR ([Status]) collate Latin1_General_100_BIN2='IN_PROGRESS' OR ([Status]) collate Latin1_General_100_BIN2='OPEN')` |
| ParkingDevices | `CK_ParkingDevices_Status` | `(([Status]) collate Latin1_General_100_BIN2='MAINTENANCE' OR ([Status]) collate Latin1_General_100_BIN2='OFFLINE' OR ([Status]) collate Latin1_General_100_BIN2='ONLINE')` |
| ParkingLots | `CK_ParkingLots_Status` | `(([Status]) collate Latin1_General_100_BIN2='SUSPENDED' OR ([Status]) collate Latin1_General_100_BIN2='REJECTED' OR ([Status]) collate Latin1_General_100_BIN2='APPROVED' OR ([Status]) collate Latin1_General_100_BIN2='PENDING')` |
| ParkingSessions | `CK_ParkingSessions_Status` | `(([Status]) collate Latin1_General_100_BIN2='CANCELLED' OR ([Status]) collate Latin1_General_100_BIN2='EXPIRED' OR ([Status]) collate Latin1_General_100_BIN2='COMPLETED' OR ([Status]) collate Latin1_General_100_BIN2='PAID' OR ([Status]) collate Latin1_Gene` |
| PaymentTransactions | `CK_PaymentTransactions_Status` | `(([Status]) collate Latin1_General_100_BIN2='FAILED' OR ([Status]) collate Latin1_General_100_BIN2='COMPLETED' OR ([Status]) collate Latin1_General_100_BIN2='PENDING')` |
| Reservations | `CK_Reservations_DepositStatus` | `([DepositStatus] IS NULL OR (([DepositStatus]) collate Latin1_General_100_BIN2='FORFEITED' OR ([DepositStatus]) collate Latin1_General_100_BIN2='REFUNDED' OR ([DepositStatus]) collate Latin1_General_100_BIN2='APPLIED' OR ([DepositStatus]) collate Latin1_Ge` |
| Reservations | `CK_Reservations_Plate` | `(datalength([Plate])=(16) AND ([Plate]) collate Latin1_General_100_BIN2 like '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]')` |
| Reservations | `CK_Reservations_Status` | `(([Status]) collate Latin1_General_100_BIN2='CANCELLED' OR ([Status]) collate Latin1_General_100_BIN2='EXPIRED' OR ([Status]) collate Latin1_General_100_BIN2='USED' OR ([Status]) collate Latin1_General_100_BIN2='ARRIVED' OR ([Status]) collate Latin1_Genera` |
| Vehicles | `CK_Vehicles_Plate` | `(datalength([Plate])=(16) AND ([Plate]) collate Latin1_General_100_BIN2 like '[0-9][0-9][A-Z][0-9][0-9][0-9][0-9][0-9]')` |

## Ranh giới SQL và ứng dụng

SQL lưu trạng thái nghiệp vụ theo mỗi bản ghi. CHECK chặn giá trị ngoài tập hợp; service kiểm soát chuyển trạng thái, phân quyền, giao dịch đồng thời. Số suất còn trống, mức đầy và giờ hoạt động suy ra từ dữ liệu SQL, không lưu trùng. Phí lấy snapshot biểu giá lúc vào; bản mới 60 phút, không miễn phí đầu. Barie đóng/mở chỉ mô phỏng theo kết quả cổng, không tạo thêm bảng.
Các FK lịch sử ô/ROI đã ghi nhận phải giữ nguyên; không tự xóa. Các trường cấu hình ngân hàng và quyền lợi legacy không công bố, không thực hiện thanh toán/phần cứng thật.
