# Giai đoạn 1 · Phân quyền và nhật ký

Ngày 15/12/2026 · [Kế hoạch](../PROJECT_PLAN.md) · [003](003-access-control/tasks.md) · [011](011-admin-audit/tasks.md)

Đã thực hiện 8 công việc của hai tính năng. Build thành công với 0 lỗi, 0 cảnh báo. 22 kiểm thử Rules đạt. EF không phát hiện thay đổi mô hình chưa có migration.

## Kết quả HTTP và SQL Server

Đã thử nâng cấp database demo có tài khoản cũ, xác minh đăng nhập hợp lệ chuyển giá trị băm cũ sang PasswordHasher. Sau đó chạy lại [bộ kiểm thử](../tests/PhaseOne/access-audit.cjs) trên database mới hoàn toàn. Hai database thử đã được dọn.

| Ca | Kết quả đạt |
|---|---|
| TC-003-1 | Nhân viên vào trang cổng, bị từ chối ở trang chủ bãi và quản trị. Chủ khác không khóa được nhân viên. |
| TC-003-2 | Khóa rồi mở lại không phục hồi phiên cũ. Đổi vai trò và đăng xuất đều chặn truy cập bằng phiên đang thử. |
| TC-003-3 | Hồ sơ nhận tên hợp lệ, giữ nguyên vai trò và email khi gửi kèm giá trị khác. |
| TC-003-4 | Đổi mật khẩu cần mật khẩu hiện tại. Cấp lại hủy cả hai phiên thử và trang nhân viên không hiện mật khẩu mới. |
| TC-011-1 | Chặn tự khóa admin, khóa nhân viên và cấp lại cho chủ từ sai bãi. |
| TC-011-2 | Khóa đúng tài khoản ghi đúng một sự kiện và thay đổi trạng thái. |
| TC-011-3 | Đổi giá 25.000 thành 31.000 đồng. Chủ đúng bãi và admin xem được. Chủ khác không thấy dòng sự kiện dù có mã. Lọc ngày loại được sự kiện. |
| TC-011-4 | Ép SQL từ chối ghi nhật ký khi đổi giá lên 42.000 đồng. Giá vẫn 31.000, số sự kiện không tăng. Các trường nhật ký kiểm tra không có mật khẩu, tên, email hoặc số điện thoại mẫu. |

Để chạy lại, dùng một database thử mới trên `.\SQLEXPRESS` có tên dạng `SmartParking_Test_P1_` kèm 8 chữ số thập lục phân viết hoa. Đặt `SP_TEST_DB` bằng tên đó và trỏ `ConnectionStrings__DefaultConnection` tới đúng database thử. Chạy migration và seed trong Development theo [README](../README.md) với mật khẩu ngẫu nhiên riêng. Chạy ứng dụng thử tại http://localhost:5176 bằng cấu hình này. Trong phiên chạy Node, đặt `SP_TEST_PASSWORD` bằng mật khẩu admin vừa tạo rồi chạy `node tests/PhaseOne/access-audit.cjs` từ gốc repo với Node có fetch và sqlcmd trên PATH. Mỗi lần chạy cần dữ liệu mới vì bộ thử thay đổi tài khoản, giá và tạo ràng buộc SQL tạm.

## Máy phát triển

- Đã sao lưu COPY_ONLY kèm CHECKSUM và chạy RESTORE VERIFYONLY thành công với `SmartParking_Local_before_P1_7C3E419D.bak` trong thư mục Backup của SQL Express. Chưa diễn tập phục hồi từ tệp này.
- [Migration](../Migrations/20261215083315_PhaseOneAccessAudit.cs) nâng SmartParking_Local từ 8 lên 9 migration. Có 7 SessionVersion khác nhau, 0 sự kiện ngay sau nâng cấp. Số dòng trước và sau giữ nguyên ở 7 tài khoản, 3 bãi, 4 lượt, 518 ô, 12 thiết bị, 3 gói, 0 đặt chỗ, 0 giao dịch.
- Watch trên cổng 5075 trả HTTP 200 tại trang chủ, có mã tải lại trình duyệt. Khách vào /Audit được chuyển tới đăng nhập. Phiên trước nâng cấp cần đăng nhập lại. Mật khẩu cũ giữ nguyên đến khi người dùng đổi.
- Trang /Audit dùng chung cho admin và chủ bãi. Nhật ký ghi các thay đổi được chọn qua SaveChangesAsync của ứng dụng. Không dựng lại quá khứ, không bao phủ chỉnh sửa SQL trực tiếp, seed ngoại tuyến hoặc mọi lần truy cập bị từ chối.

Chưa xác minh webcam thật, tọa độ thực địa hoặc chạy lại trên thiết bị thiếu WebGL trong vòng này. Các phép thử thiết bị thuộc nghiệm thu giai đoạn 4. Kết quả trên chỉ áp dụng cho các ca đã nêu, chưa thay thế vòng kiểm thử toàn hệ thống.
