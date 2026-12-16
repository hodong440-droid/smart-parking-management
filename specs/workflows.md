# Quy trình nghiệp vụ

[Mục lục](README.md) · [Quyền theo vai trò](permissions.md) · [Trường hợp kiểm thử](testing.md)

## 1. Từ đăng ký đến vận hành

Chủ bãi nhập địa chỉ, giờ, giá, tọa độ và chọn chế độ. Bãi thường cần sức chứa, bãi theo ô cần sơ đồ hợp lệ. Quản trị kiểm tra hồ sơ. Chủ bãi gán nhân viên và thiết bị. Sơ đồ sau mô tả mục tiêu kiểm soát chuyển trạng thái trong 004.

```mermaid
stateDiagram-v2
    [*] --> PENDING
    PENDING --> APPROVED : Duyệt
    PENDING --> REJECTED : Trả hồ sơ có lý do
    REJECTED --> PENDING : Sửa và gửi lại
    APPROVED --> SUSPENDED : Ngừng nhận mới
    SUSPENDED --> APPROVED : Xác minh và mở lại
```

Khi khóa, áp dụng [D03](decisions.md). Khóa bãi, khóa người dùng và hết hạn gói là ba sự kiện độc lập.

## 2. Từ tìm bãi đến nhận xe

```mermaid
sequenceDiagram
    actor K as Khách
    participant W as Website
    participant B as Dịch vụ bãi
    participant Q as SQL Server
    actor N as Nhân viên
    K->>W: Tìm bãi, chọn GPS hoặc lộ trình mẫu
    W->>B: Kiểm tra cổng, tuyến và thời hạn
    B-->>K: Giá, số suất, thời gian dự kiến
    alt Có đặt trước
        K->>B: Số điện thoại và biển ô tô
        B-->>K: OTP demo
        K->>B: Xác nhận OTP và thời lượng
        B->>Q: Kiểm lại, khóa giao dịch và ghi HELD
        Q-->>K: Mã đặt và hạn cố định
        K->>N: Đến cổng đúng bãi
        N->>B: Đánh dấu ARRIVED trước hạn
    else Vãng lai
        K->>N: Đến cổng
    end
    N->>N: Đọc biển và xác nhận bằng mắt
    N->>B: Gửi biển và SĐT tùy chọn cho khách vãng lai
    B->>Q: Kiểm tra bãi, sức chứa, mã và lượt mở
    alt Hợp lệ
        B->>Q: Mở lượt, gán ô nếu có, dùng suất trong cùng giao dịch
        B-->>N: Xác nhận vào và ô gợi ý
        N-->>K: Hướng dẫn đỗ xe
    else Sai biển, sai bãi, hết chỗ hoặc đang khóa
        B-->>N: Báo lý do, không tạo lượt
    end
```

Khách từ chối GPS vẫn được tìm kiếm. Điểm khách kéo trên bản đồ chỉ phục vụ xem đường. Bãi chưa xác minh sức chứa không được xác nhận giữ. Nếu giữ thất bại, khách tự chọn bãi khác. Mã đặt không cấp quyền xem phí.

## 3. Vòng đời đặt chỗ

```mermaid
stateDiagram-v2
    [*] --> HELD : OTP và điều kiện hợp lệ
    HELD --> CANCELLED : Khách hủy hoặc xử lý ngoại lệ
    HELD --> EXPIRED : Đến hạn chưa ghi nhận đến
    HELD --> ARRIVED : Nhân viên xác nhận trước hạn
    HELD --> USED : Nhận xe khớp biển và bãi
    ARRIVED --> USED : Đúng biển, đúng bãi, cho vào
    ARRIVED --> CANCELLED : Đã xác minh xe chưa vào
    ARRIVED --> ARRIVED : Quá hạn xử lý, chờ đối chiếu
```

| Sự kiện | Suất giữ | Xe trong bãi | Thay đổi suất còn nhận |
|---|---:|---:|---:|
| Chờ OTP | 0 | 0 | 0 |
| Xác nhận giữ | +1 | 0 | −1 |
| Xác nhận đến | 0 | 0 | 0 |
| Nhận xe đã giữ | −1 | +1 | 0 |
| Nhận xe vãng lai | 0 | +1 | −1 |
| Hủy hoặc hết hạn trước khi vào | −1 | 0 | +1 |
| Đổi ô hợp lệ, thanh toán | 0 | 0 | 0 |
| Xe ra | 0 | −1 | +1 |

Các số là thay đổi trên bãi đủ điều kiện, không có thay đổi khác đồng thời. Hết hạn HELD chỉ trả một lần. Quá thời gian ARRIVED không tự trả. Khôi phục qua OTP mới chỉ trả suất chưa sử dụng. Khi xe đã vào, tra phí theo D05.

## 4. Đỗ xe và trả phí

Theo [D05](decisions.md), khách dùng biển, số đã liên kết và OTP mới để xem phí. Khách không có số thanh toán tại cổng. Nhân viên kiểm tra lượt, thu đúng phần còn thiếu và đối chiếu xe trước khi cho ra.

Bãi thường ghi nhận theo lượt. Bãi có sơ đồ gợi ý ô theo lối đi từ cổng. Nếu khách đỗ khác dự kiến, nhân viên xác nhận ô hợp lệ rồi đổi trong giao dịch. Không được dùng ô bảo trì hoặc đang gán cho xe khác.

```mermaid
stateDiagram-v2
    [*] --> PARKING : Qua cổng
    PARKING --> COMPLETED : Không còn phí và xe ra
    PARKING --> PAID : Xác nhận thanh toán
    PAID --> PAID : Có chênh lệch, trả bổ sung
    PAID --> COMPLETED : Hợp lệ và xe ra
    COMPLETED --> [*]
```

Mỗi báo giá tạo hoặc dùng lại một giao dịch PENDING. Báo giá thay thế làm giao dịch cũ không còn dùng được. Chỉ COMPLETED là khoản đã thu. Báo giá hết hạn chưa được ghi nhận không tự động trở thành khoản thu. Xem [quy tắc D01](decisions.md). Không tự chuyển lượt ở lâu sang EXPIRED.

## 5. Chốt số liệu và xử lý sự cố

1. Nhân viên bàn giao danh sách xe còn gửi, PAID chưa ra, ARRIVED cần kiểm tra và sự cố chưa giải quyết.
2. Chủ bãi đối chiếu toàn bộ tiền thành công theo mã lượt với tổng đã thu. Doanh thu từng kỳ lấy theo ngày từng khoản, không theo ngày ra xe.
3. Với gia hạn, đối chiếu mã yêu cầu, giá và số kỳ với hạn mới trên sổ riêng. Loại các điều chỉnh quản trị khỏi tiền thu.
4. Nếu mất kết nối, đọc lại theo mã yêu cầu hoặc giao dịch trước khi thử lại. Nếu trạng thái mâu thuẫn, giữ bằng chứng và chuyển người có thẩm quyền. Ghi kết luận, người giải quyết, thời gian và thay đổi. Các sổ mới là mục tiêu 009–012.
