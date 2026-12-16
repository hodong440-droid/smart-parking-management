# Từ điển dữ liệu SmartParking_Local

[Kiến trúc](architecture.md) · [Mục lục](README.md)

Đối chiếu danh mục SQL Server ngày 15/12/2026 với [mô hình EF](../Data/AppDbContext.cs). Có 169 cột trên 13 bảng nghiệp vụ và 15 khóa ngoại (bổ sung `Incidents` và `ServiceRenewals`, cùng các cột lý do trạng thái bãi, xử lý suất giữ, bản chụp biểu giá D01 và cờ giao dịch mô phỏng). Bảng kỹ thuật `__EFMigrationsHistory` lưu 14 migration đến `20261215141638_PhaseThreePricingReconciliation`. Danh sách dưới đây mô tả cấu trúc, không chứa dữ liệu khách.

## Sơ đồ quan hệ

```mermaid
erDiagram
    ParkingLots ||--o{ ParkingSessions : "ParkingLotId"
    ParkingLots |o--o{ Users : "ParkingLotId"
    ParkingLots ||--o{ ParkingMapCells : "ParkingLotId"
    ParkingLots ||--o{ ParkingDevices : "ParkingLotId"
    ParkingLots ||--o{ Reservations : "ParkingLotId"
    ParkingSessions ||--o| GatePhotos : "SessionId"
    ParkingSessions ||--o{ PaymentTransactions : "SessionId"
    ParkingSessions |o--o| Reservations : "SessionId"
    Users ||--o{ ParkingLots : "OwnerId"
    ParkingMapCells |o--o{ ParkingSessions : "SlotId"
    ServicePackages |o--o{ ParkingLots : "ServicePackageId"
    ParkingLots ||--o{ Incidents : "ParkingLotId"
    ParkingLots ||--o{ ServiceRenewals : "ParkingLotId"
    ServicePackages |o--o{ ServiceRenewals : "PackageId"
    Incidents {
        bigint Id PK
        int ParkingLotId FK
        guid Version
        nvarchar Status
    }
    ServiceRenewals {
        bigint Id PK
        int ParkingLotId FK
        int PackageId FK
        guid RequestId UK
        decimal Amount
    }
    AuditEvents {
        bigint Id PK
        int ActorId
        int ParkingLotId
        guid CorrelationId
    }
    Users {
        guid SessionVersion
        int Id PK
        nvarchar Role
        int ParkingLotId FK
    }
    ParkingLots {
        int Id PK
        int OwnerId FK
        nvarchar Name
        nvarchar Status
        int ServicePackageId FK
    }
    ParkingDevices {
        int Id PK
        int ParkingLotId FK
        nvarchar Name
        nvarchar Status
    }
    ParkingMapCells {
        bigint Id PK
        int ParkingLotId FK
        nvarchar SlotCode
        nvarchar Status
    }
    Vehicles ||--o{ ParkingSessions : "VehicleId + LicensePlateNormalized"
    Vehicles {
        bigint Id PK
        nvarchar Plate UK
    }
    ParkingSessions {
        bigint VehicleId FK
        bigint Id PK
        int ParkingLotId FK
        nvarchar Status
        bigint SlotId FK
        int PricingVersion
        nvarchar PhoneKey
        uniqueidentifier Ticket
    }
    PaymentTransactions {
        bigint Id PK
        bigint SessionId FK
        nvarchar PaymentRef
        nvarchar Status
    }
    Reservations {
        bigint Id PK
        uniqueidentifier Code
        int ParkingLotId FK
        nvarchar Status
        bigint SessionId FK
    }
    ServicePackages {
        int PackageId PK
        nvarchar PackageName
    }
```

Một chủ có thể sở hữu nhiều bãi. Một nhân viên có tối đa một bãi được phân công. Một lượt có thể phát sinh nhiều giao dịch và tối đa một đặt chỗ. Khách vãng lai không có bản ghi đặt. Ô đỗ có thể được sử dụng nhiều lần theo thời gian, liên kết hiện tại bị xóa khi trả ô.

## Cách đọc

NN là cột bắt buộc trong SQL, NULL là cột cho phép thiếu. IDENTITY là số do SQL Server cấp. Mốc có hậu tố Utc dùng UTC. Lượt và giao dịch cũ dùng giờ máy chủ, cần thống nhất múi giờ khi đối soát. Các tập trạng thái trong diễn giải đến từ mã nghiệp vụ. Không mặc định SQL có ràng buộc kiểm tra mọi giá trị.

## AuditEvents

Lưu lịch sử từ giai đoạn 1. Mã tác nhân, bãi và đối tượng là tham chiếu lịch sử, không ràng buộc khóa ngoại. Chỉ mục theo (ParkingLotId, OccurredUtc, Id), (Action, OccurredUtc) và CorrelationId.

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK IDENTITY | Mã sự kiện |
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

## Users

Tài khoản nội bộ

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `Id` | int | NN · PK IDENTITY | Mã tài khoản |
| `Email` | nvarchar(150) | NN | Email đăng nhập duy nhất |
| `SessionVersion` | uniqueidentifier | NN · NEWID() | Kiểm tra phiên và cập nhật đồng thời |
| `PasswordHash` | nvarchar(max) | NN | Giá trị băm mật khẩu, không hiển thị |
| `FullName` | nvarchar(120) | NN | Tên hiển thị |
| `Phone` | nvarchar(20) | NN | Số liên hệ |
| `Role` | nvarchar(20) | NN | ADMIN, OWNER hoặc STAFF |
| `IsActive` | bit | NN | Còn được sử dụng tài khoản |
| `ParkingLotId` | int | NULL · ParkingLots.Id · ON DELETE SET_NULL | Bãi được phân công cho STAFF, khác với quan hệ sở hữu |
| `CreatedAt` | datetime2(7) | NN | Ngày tạo |
| `Shift` | nvarchar(50) | NULL | Nhãn ca hiện tại, không lưu lịch sử |

- Duy nhất trên `Email`.
- Chỉ mục trên `ParkingLotId`.

## ParkingLots

Hồ sơ bãi, giá và gói dịch vụ

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `StatusReason` | nvarchar(200) | NULL | Lý do trạng thái gần nhất |
| `Id` | int | NN · PK IDENTITY | Mã bãi |
| `OwnerId` | int | NN · Users.Id · ON DELETE NO_ACTION | Người sở hữu, ứng dụng kiểm tra vai trò OWNER |
| `Name` | nvarchar(150) | NN | Tên công khai |
| `Address` | nvarchar(250) | NN | Địa chỉ |
| `OpenHours` | nvarchar(100) | NN | 24/7 hoặc khung giờ mở cửa |
| `Status` | nvarchar(20) | NN | PENDING, APPROVED, REJECTED, SUSPENDED |
| `GraceMinutes` | int | NN | Ngưỡng miễn tính theo phút |
| `UnitMinutes` | int | NN | Số phút mỗi đơn vị tính phí |
| `PricePerUnit` | decimal(18,2) | NN | Đồng trên một đơn vị |
| `MaxDailyPrice` | decimal(18,2) | NULL | Trần đồng trong 24 giờ, trống nếu không giới hạn |
| `ExitWindowMinutes` | int | NN | Phút được ra sau khi trả |
| `StaleSessionHours` | int | NN | Số giờ trước khi cảnh báo lượt lâu |
| `CreatedAt` | datetime2(7) | NN | Thời điểm tạo |
| `MapCols` | int | NN · DEFAULT `((0))` | Số cột sơ đồ |
| `MapRows` | int | NN · DEFAULT `((0))` | Số hàng sơ đồ |
| `BankAccountName` | nvarchar(120) | NULL | Tên chủ tài khoản nhận tiền |
| `BankAccountNumber` | nvarchar(40) | NULL | Số tài khoản nhận tiền |
| `BankName` | nvarchar(80) | NULL | Ngân hàng |
| `ServicePlanExpiresAt` | datetime2(7) | NN · DEFAULT `('0001-01-01T00:00:00.0000000')` | Hạn dùng gói |
| `ServicePlanName` | nvarchar(100) | NN · DEFAULT `(N'')` | Tên gói lưu tại bãi |
| `ServicePackageId` | int | NULL · ServicePackages.PackageId · ON DELETE SET_NULL | Gói liên kết nếu có |
| `Capacity` | int | NULL | Sức chứa bãi theo lượt |
| `DemoLocation` | bit | NN · DEFAULT `(CONVERT([bit],(0)))` | Cổng dùng tọa độ mẫu |
| `GateLatitude` | float | NULL | Vĩ độ cổng theo độ |
| `GateLongitude` | float | NULL | Kinh độ cổng theo độ |
| `UsesMap` | bit | NN · DEFAULT `(CONVERT([bit],(1)))` | Bật quản lý theo sơ đồ |

- Chỉ mục trên `OwnerId`.
- Chỉ mục trên `ServicePackageId`.

## ParkingDevices

Danh mục thiết bị của từng bãi

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `Id` | int | NN · PK IDENTITY | Mã thiết bị |
| `ParkingLotId` | int | NN · ParkingLots.Id · ON DELETE CASCADE | Bãi lắp đặt |
| `Name` | nvarchar(120) | NN | Tên hiển thị |
| `DeviceType` | nvarchar(30) | NN | CAMERA_ANPR, BARRIER hoặc SENSOR |
| `Location` | nvarchar(100) | NN | Vị trí lắp đặt |
| `Status` | nvarchar(20) | NN | ONLINE, OFFLINE hoặc MAINTENANCE |
| `LastCheckedAt` | datetime2(7) | NN | Lần cập nhật kiểm tra gần nhất |
| `StreamUrl` | nvarchar(500) | NULL | Địa chỉ luồng ảnh nếu có, hạn chế hiển thị công khai |

- Chỉ mục trên `ParkingLotId`.

## ParkingMapCells

Lưới nhiều tầng gồm ô đỗ và hạ tầng

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK IDENTITY | Mã ô lưới |
| `ParkingLotId` | int | NN · ParkingLots.Id · ON DELETE CASCADE | Bãi chứa ô |
| `Row` | int | NN | Hàng từ 0 |
| `Col` | int | NN | Cột từ 0 |
| `CellType` | nvarchar(20) | NN | EMPTY, ROAD, SLOT, ENTRANCE, EXIT, WALL, RAMP_UP hoặc RAMP_DOWN |
| `SlotCode` | nvarchar(20) | NULL | Mã ô đỗ trên sơ đồ |
| `Zone` | nvarchar(50) | NULL | Khu vực |
| `Status` | nvarchar(20) | NN | AVAILABLE, OCCUPIED hoặc MAINTENANCE, cần đối chiếu lượt |
| `Floor` | int | NN · DEFAULT `((0))` | Tầng từ 1 |

- Duy nhất trên `ParkingLotId, Floor, Row, Col`.

## Vehicles

Mỗi biển viết liền có một mã trên toàn hệ thống, tạo khi xe thực sự vào lần đầu. Ví dụ Id 1 hiển thị thành XE000001. Mã này không cấp quyền đặt chỗ hoặc thanh toán.

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `Id` | bigint | NN · PK IDENTITY | Số định danh xe |
| `Plate` | nvarchar(20) | NN · UNIQUE | Biển ô tô viết liền, in hoa |

Vehicles và Reservations chỉ nhận biển viết liền gồm 2 số, 1 chữ cái in hoa và 5 số cuối. Khóa duy nhất ghép Id và Plate giúp SQL từ chối lượt có mã xe không khớp biển.

## ParkingSessions

Lượt xe đã qua cổng

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `PricingVersion` | int | NN | 0 cho lượt cũ, 1 cho D01 |
| `AppliedUnitMinutes` | int | NULL | Phút mỗi đơn vị tính lúc vào |
| `AppliedPricePerUnit` | decimal(18,2) | NULL | Đơn giá lúc vào |
| `AppliedMaxDailyPrice` | decimal(18,2) | NULL | Trần mỗi 24 giờ lúc vào, trống nếu không giới hạn |
| `AppliedGraceMinutes` | int | NULL | Số phút miễn lúc vào |
| `AppliedExitWindowMinutes` | int | NULL | Hạn ra sau khi trả tiền |
| `Id` | bigint | NN · PK IDENTITY | Mã lượt nội bộ |
| `ParkingLotId` | int | NN · ParkingLots.Id · ON DELETE NO_ACTION | Bãi đã nhận xe |
| `VehicleId` | bigint | NN · Vehicles.Id cùng biển · ON DELETE NO_ACTION | Mã xe dùng lại giữa các lượt |
| `LicensePlateNormalized` | nvarchar(20) | NN | Biển dùng cho đối chiếu |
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
| `SlotId` | bigint | NULL · ParkingMapCells.Id · ON DELETE NO_ACTION | Ô đang gán, giải phóng khi ra |
| `PhoneKey` | nvarchar(64) | NULL | HMAC của SĐT cho riêng lượt này, trống nếu chỉ thu tại cổng |
| `Ticket` | uniqueidentifier | NN · DEFAULT `(newid())` | Mã nội bộ cũ, không cấp quyền tra cứu |

- Chỉ mục trên `LicensePlateNormalized`.
- Chỉ mục trên `ParkingLotId`.
- Duy nhất trên `ParkingLotId, LicensePlateNormalized` khi `([Status] IN ('PARKING', 'PAID'))`.
- Duy nhất trên `SlotId` khi `([SlotId] IS NOT NULL AND ([Status] IN ('PARKING', 'PAID')))`.
- Chỉ mục trên `Status`.
- Duy nhất trên `Ticket`.

## GatePhotos

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `SessionId` | bigint | NN · PK · ParkingSessions.Id · ON DELETE CASCADE | Một ảnh tùy chọn khi xe còn gửi |
| `Jpeg` | varbinary(max) | NN | Ảnh đã thu nhỏ, xóa khi xác nhận ra |

## PaymentTransactions

Từng lần báo giá và thu phí gửi xe

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `IsSimulated` | bit | NN | Giao dịch mô phỏng |
| `Id` | bigint | NN · PK IDENTITY | Mã giao dịch |
| `SessionId` | bigint | NN · ParkingSessions.Id · ON DELETE CASCADE | Lượt gửi liên quan |
| `Method` | nvarchar(20) | NULL | CASH, TRANSFER hoặc ONLINE, dữ liệu cũ có thể trống |
| `CollectedById` | int | NULL | Mã nhân viên xác nhận tại cổng |
| `PaymentRef` | nvarchar(50) | NN | Tham chiếu chống ghi nhận lặp |
| `Amount` | decimal(18,2) | NN | Số tiền bằng đồng |
| `Status` | nvarchar(20) | NN | PENDING, COMPLETED hoặc FAILED |
| `CreatedAt` | datetime2(7) | NN | Thời điểm lập |
| `PaidAt` | datetime2(7) | NULL | Thời điểm ghi nhận thu |

- Duy nhất trên `PaymentRef`.
- Chỉ mục trên `SessionId`.

## Reservations

Suất giữ trước khi nhận xe

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `ResolvedUtc` | datetime2(7) | NULL | Lúc kết luận |
| `ResolvedById` | int | NULL | Người kết luận |
| `ResolutionReason` | nvarchar(160) | NULL | Lý do xử lý suất |
| `Id` | bigint | NN · PK IDENTITY | Mã nội bộ |
| `Code` | uniqueidentifier | NN | Mã đặt của khách |
| `ParkingLotId` | int | NN · ParkingLots.Id · ON DELETE NO_ACTION | Bãi được giữ |
| `PhoneKey` | nvarchar(64) | NN | HMAC của số đã chuẩn hóa |
| `Plate` | nvarchar(20) | NN | Biển chuẩn hóa |
| `Status` | nvarchar(12) | NN | HELD, ARRIVED, USED, EXPIRED, CANCELLED |
| `CreatedUtc` | datetime2(7) | NN | Thời điểm tạo UTC |
| `ExpiresUtc` | datetime2(7) | NN | Hạn giữ hoặc hạn đối chiếu UTC |
| `ArrivedUtc` | datetime2(7) | NULL | Lúc ghi nhận đến UTC |
| `DistanceMeters` | int | NN | Quãng đường lái xe tính bằng mét |
| `TravelSeconds` | int | NN | Thời gian lái xe tính bằng giây |
| `IsDemo` | bit | NN | Lộ trình mô phỏng |
| `SessionId` | bigint | NULL · ParkingSessions.Id · ON DELETE NO_ACTION | Lượt được tạo khi nhận xe |
| `RequestId` | uniqueidentifier | NN · DEFAULT `(newid())` | Định danh yêu cầu gửi lặp |

- Duy nhất trên `Code`.
- Chỉ mục trên `ParkingLotId, Status, ExpiresUtc`.
- Duy nhất trên `PhoneKey` khi `([Status] IN ('HELD', 'ARRIVED'))`.
- Duy nhất trên `Plate` khi `([Status] IN ('HELD', 'ARRIVED'))`.
- Duy nhất trên `RequestId`.
- Duy nhất trên `SessionId` khi `([SessionId] IS NOT NULL)`.

## ServicePackages

Danh mục gói dịch vụ bãi

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `PackageId` | int | NN · PK IDENTITY | Mã gói |
| `PackageName` | nvarchar(120) | NN | Tên gói |
| `Description` | nvarchar(500) | NN | Nội dung giới thiệu |
| `Price` | decimal(18,2) | NN | Giá gói bằng đồng |
| `DurationDays` | int | NN | Độ dài kỳ, giá trị 30 hiện được xử lý theo tháng lịch |
| `MaxParkingLots` | int | NULL | Giới hạn số bãi |
| `MaxSlotsPerLot` | int | NULL | Giới hạn ô mỗi bãi |
| `MaxLanes` | int | NULL | Giới hạn làn camera |
| `MaxStaff` | int | NULL | Giới hạn nhân viên |
| `AllowAutoBarrier` | bit | NN | Quyền cấu hình barie |
| `AllowSlotSensor` | bit | NN | Quyền cấu hình cảm biến |
| `AllowExportReport` | bit | NN | Quyền xuất báo cáo được khai báo |
| `IsActive` | bit | NN | Gói được mở cho đăng ký |



## Incidents

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `ResolvedUtc` | datetime2(7) | NULL | Lúc kết luận |
| `UpdatedUtc` | datetime2(7) | NULL | Thời gian sửa |
| `CreatedUtc` | datetime2(7) | NN | Thời gian tạo |
| `Conclusion` | nvarchar(200) | NULL | Nội dung kết luận |
| `Resolution` | nvarchar(32) | NULL | Mã kết quả |
| `ResolvedById` | int | NULL | Người kết luận |
| `ClaimedById` | int | NULL | Người tiếp nhận |
| `Summary` | nvarchar(200) | NN | Mô tả sự cố |
| `Version` | uniqueidentifier | NN | Phiên bản để chặn kết luận trùng |
| `Status` | nvarchar(16) | NN | OPEN, IN_PROGRESS hoặc RESOLVED |
| `TargetId` | bigint | NN | Mã đối tượng |
| `TargetType` | nvarchar(32) | NN | Loại đối tượng |
| `Kind` | nvarchar(32) | NN | Loại sự cố |
| `ParkingLotId` | int | NN · ParkingLots.Id · ON DELETE NO_ACTION | Bãi liên quan |
| `Id` | bigint | NN · PK IDENTITY | Khóa chính |

## ServiceRenewals

| Cột | Kiểu SQL | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| `CreatedAt` | datetime2(7) | NN | Thời gian lập chứng từ |
| `Reason` | nvarchar(200) | NULL | Lý do điều chỉnh |
| `ActorRole` | nvarchar(20) | NN | Vai trò lúc thực hiện |
| `ActorId` | int | NN | Người thực hiện |
| `IsSimulated` | bit | NN | Giao dịch mô phỏng |
| `Source` | nvarchar(24) | NN | DEMO_RENEWAL hoặc ADMIN_ADJUST |
| `NewExpiresAt` | datetime2(7) | NN | Hạn sau |
| `PreviousExpiresAt` | datetime2(7) | NN | Hạn trước |
| `Amount` | decimal(18,2) | NN | Tiền gia hạn, bằng 0 khi điều chỉnh |
| `Periods` | int | NN | Số kỳ gia hạn |
| `UnitPrice` | decimal(18,2) | NN | Giá mỗi kỳ |
| `PackageName` | nvarchar(120) | NN | Tên gói lưu trên chứng từ |
| `PackageId` | int | NULL · ServicePackages.PackageId · ON DELETE SET_NULL | Gói tại thời điểm ghi |
| `ParkingLotId` | int | NN · ParkingLots.Id · ON DELETE NO_ACTION | Bãi liên quan |
| `RequestId` | uniqueidentifier | NN · UNIQUE | Khóa chống ghi trùng |
| `Id` | bigint | NN · PK IDENTITY | Khóa chính |

## Ranh giới giữa SQL và ứng dụng

- Chỉ mục lượt mở theo cặp bãi và biển. Dịch vụ còn chặn biển đang có lượt mở ở bãi khác. Khóa ngoại SlotId không tự kiểm tra ô cùng bãi. Dịch vụ phải đối chiếu bãi, loại ô, đường tới ô và trạng thái.
- Chỉ mục có điều kiện theo HELD và ARRIVED dựa trên trạng thái. Khi đọc, ứng dụng loại HELD quá hạn theo UTC. Trước khi ghi, giao dịch chuyển bản ghi quá hạn sang EXPIRED.
- Đã bổ sung bảng `Incidents` (chống mở trùng sự cố cùng loại trên cùng đối tượng qua chỉ mục lọc `[Status] IN ('OPEN','IN_PROGRESS')` và chống kết luận trùng bằng `Version`), bảng `ServiceRenewals` (khóa duy nhất `RequestId`, tách `DEMO_RENEWAL` và `ADMIN_ADJUST` 0đ khỏi `PaymentTransactions`), và bản chụp biểu giá `PricingVersion` / `Applied*` trên `ParkingSessions` (phiên bản `0` cho lượt cũ, `1` cho quy tắc D01). Chưa tạo bảng lịch sử đổi ô hoặc lịch sử phân ca riêng (hiện truy vết qua `AuditEvents`). Xem [báo cáo giai đoạn 2–4](phase-2-3-report.md).
