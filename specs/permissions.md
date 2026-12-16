# Use Case và ma trận phân quyền

[Mục lục](README.md) · [Quy trình](workflows.md) · [Tài khoản](003-access-control/spec.md)

## Sơ đồ theo tác nhân

```mermaid
flowchart LR
  K["Khách lái ô tô"] --> U1(["Tìm bãi và so giá"])
  K --> U2(["Đặt, hủy và khôi phục mã"])
  K --> U3(["Xem ô, tra phí và trả mô phỏng"])
  U2 --> OTP(["Xác minh OTP khi đặt hoặc tìm lại"])
  N["Nhân viên"] --> U4(["Đối chiếu mã và biển"])
  N --> U5(["Nhận xe, đổi ô và trả xe"])
  N --> U6(["Xử lý ngoại lệ tại bãi"])
  C["Chủ bãi"] --> U7(["Đăng ký bãi, giá, sơ đồ và thiết bị"])
  C --> U8(["Phân công nhân sự"])
  C --> U9(["Gia hạn và đối soát"])
  C --> U10(["Xem báo cáo và lịch sử"])
  A["Quản trị viên"] --> U10
  A --> U11(["Duyệt và tạm khóa bãi"])
  A --> U12(["Quản lý tài khoản, gói và hạn"])
```

## Quyền đích dùng cho nghiệm thu

Dấu — nghĩa là vai trò không được cấp quyền nghiệp vụ đó. Mọi người đều có thể dùng chức năng công khai với điều kiện của khách. Chức danh quản trị không tự cấp quyền vận hành cổng. Đây là ma trận mục tiêu, xem phần chênh với mã đang chạy bên dưới.

| Tác vụ | Khách | Nhân viên | Chủ bãi | Quản trị |
|---|---|---|---|---|
| Tìm và xem sơ đồ | Bãi công khai | Công khai | Công khai | Công khai |
| Giữ hoặc khôi phục | OTP đúng mục đích | — | — | — |
| Hủy khi HELD | Mã đặt | Theo 012, có lý do | — | — |
| Xem phí, thanh toán thử | Biển + SĐT + OTP | Thu tại bãi được giao | — | — |
| Cập nhật hồ sơ cá nhân | — | Chính mình | Chính mình | Chính mình |
| Đối chiếu ảnh và biển tại cổng | — | Bãi được giao | — | — |
| Xác nhận đến, vào, ra, đổi ô | — | Bãi được giao | — | — |
| Đánh dấu ô bận hoặc trống | — | Ô hợp lệ trong bãi | — | — |
| Bảo trì ô, nhập sơ đồ, điều chỉnh giá và cổng | — | — | Bãi sở hữu | — |
| Quản lý thiết bị | — | Kết nối camera bãi mình | Cấu hình bãi mình | — |
| Gửi hồ sơ bãi | — | — | Bãi của mình | — |
| Duyệt, từ chối, tạm khóa, mở lại | — | — | — | Toàn hệ thống |
| Tạo chủ bãi, cấp lại mật khẩu chủ | — | — | — | Đúng đối tượng |
| Quản lý nhân viên và ca | — | — | Bãi sở hữu | Khóa tài khoản theo quyền hệ thống |
| Xem báo cáo | — | Hoạt động bãi mình | Các bãi sở hữu | Tổng hợp hệ thống |
| Cấu hình nhận tiền, gia hạn thử | — | — | Bãi sở hữu | — |
| Quản lý danh mục gói, chỉnh hạn | — | — | — | Toàn hệ thống |
| Xử lý sự cố | Báo nhân viên | Bãi được giao | Đối chiếu bãi mình | Giám sát |
| Xem nhật ký | — | — | Bãi sở hữu, đã lọc | Toàn hệ thống, đã lọc |

## Tình trạng triển khai

- [003 và 011](phase-1-report.md) đã kiểm tra quan hệ với bãi, phiên bản đăng nhập, vai trò và trạng thái tài khoản. Trang /Audit giới hạn theo chủ sở hữu hiện tại.
- 004 và 012 cho phép nhân viên đúng bãi xử lý HELD khi tạm khóa, kèm lý do. Chức năng trả suất ARRIVED đã có với điều kiện xác minh xe chưa vào.
- Gói gia hạn và sổ sự cố riêng còn thuộc phạm vi 010 và 012.
- API thiết bị và webhook là tác nhân dịch vụ, tách khỏi bốn cột người dùng. Thiếu khóa phải bị từ chối. Không đưa khóa vào giao diện.

## Kiểm chứng quyền

Với mỗi dòng tác vụ nội bộ, thử đúng vai trò, sai vai trò, đúng vai trò khác chủ hoặc khác bãi và tài khoản vừa bị khóa. Đối chiếu cả phản hồi lẫn dữ liệu sau yêu cầu. Việc ẩn nút không đủ làm bằng chứng. Dùng dữ liệu và tài khoản kiểm thử riêng.
