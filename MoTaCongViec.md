# Chi tiết công việc từng Sprint

[Trang dự án](README.md) · [Kiến trúc](sprints/03.md) · [Kế hoạch đầy đủ đến bàn giao](PROJECT_PLAN.md)

Hồ sơ bổ sung ngày 16/12/2026. Các tuần là kỳ phân nhóm theo kế hoạch. Phạm vi đóng Issue gồm tài liệu, thiết kế và đối chiếu mã.

## Sprint 1 (02/11 - 08/11): Khảo sát bài toán và phác thảo ERD

[Tài liệu 01](sprints/01.md) · [#1](https://github.com/hodong440-droid/smart-parking-management/issues/1) · Đã đóng

**Mã và hồ sơ** · [Thực thể](Models/Entities.cs) · [Cấu hình quan hệ](Data/AppDbContext.cs)

- **Task 1.1** · Xác định nhu cầu của tài xế, nhân viên cổng và chủ bãi.
- **Task 1.2** · Phác thảo ERD cho bãi, phương tiện và lượt gửi.
- **Task 1.3** · Mô tả một xe quay lại bãi sau khi đã kết thúc lượt trước.

**Kết quả cần đạt** · Phân biệt xe với từng lần gửi. Cùng một xe quay lại sẽ có lượt mới và vẫn xem được thông tin của lượt trước trong phạm vi quản lý.

**Đối chiếu** · Báo cáo gốc ghi ERD đạt 1/2. [Hồ sơ khảo sát](https://github.com/hodong440-droid/smart-parking-system/issues/19) xác nhận phạm vi ô tô, chưa chứng minh ERD hoàn chỉnh.

## Sprint 2 (09/11 - 15/11): Chuẩn hóa tài liệu và quy trình giao việc

[Tài liệu 02](sprints/02.md) · [#2](https://github.com/hodong440-droid/smart-parking-management/issues/2) · Đã đóng

**Mã và hồ sơ** · [Mẫu Issue](.github/ISSUE_TEMPLATE/cong-viec.md) · [Tiêu chí nghiệm thu](specs/testing.md)

- **Task 2.1** · Rà soát README, cấu trúc docs và kế hoạch Sprint.
- **Task 2.2** · Chuẩn hóa nhóm Issue cũ từ #2 đến #14 và mẫu giao việc.
- **Task 2.3** · Ghi lại thay đổi tài liệu để người hướng dẫn đối chiếu.

**Kết quả cần đạt** · Từ trang giới thiệu có thể lần theo kế hoạch, đọc mô tả từng việc và kiểm tra lịch sử chỉnh sửa.

**Đối chiếu** · [Lịch sử chuẩn hóa tài liệu ngày 11/11](https://github.com/hodong440-droid/smart-parking-system/commit/2babdd6edf89dd625b5e37dc9e901da5af85475e) và [nhật ký chỉnh sửa Issue](https://github.com/hodong440-droid/smart-parking-system/commit/24917250567f8b14cb88cddd4a3cc641d085e432).

## Sprint 3 (16/11 - 22/11): Phân tích yêu cầu và mô hình kiến trúc

[Tài liệu 03](sprints/03.md) · [#3](https://github.com/hodong440-droid/smart-parking-management/issues/3) · Đã đóng

**Mã và hồ sơ** · [Cấu hình ứng dụng](Program.cs) · [Đăng nhập](Controllers/AccountController.cs) · [Ma trận quyền](specs/permissions.md)

- **Task 3.1** · Phân định chức năng trong và ngoài phạm vi đồ án.
- **Task 3.2** · Mô tả kiến trúc, quan hệ dữ liệu và vòng đời lượt gửi.
- **Task 3.3** · Chia kế hoạch thành các Sprint và đối chiếu rủi ro đặt vượt sức chứa.

**Kết quả cần đạt** · Người đọc theo dõi được từ lúc giữ suất đến khi xe vào, thanh toán và rời bãi. Mỗi bước có người chịu trách nhiệm và điều kiện chuyển tiếp.

**Đối chiếu** · [Tài liệu và kế hoạch cập nhật ngày 20/11 theo giờ Việt Nam](https://github.com/hodong440-droid/smart-parking-system/commit/4cf5c6521f7d24ac87d905c4e1b4ae0a2762b863). Phương án công nghệ ban đầu đã thay đổi ở bản MVC.

## Sprint 4 (23/11 - 29/11): Thiết kế quy tắc sức chứa và chuyển suất thành lượt

[Tài liệu 04](sprints/04.md) · [#4](https://github.com/hodong440-droid/smart-parking-management/issues/4) · Đã đóng

**Mã và hồ sơ** · [Tính chỗ](Services/Availability.cs) · [Xử lý lượt](Services/ParkingOperations.cs)

- **Task 4.1** · Phân biệt bãi đếm lượt và bãi có sơ đồ.
- **Task 4.2** · Xác định cách tính suất còn lại và chuyển suất sang lượt.
- **Task 4.3** · Lập ca kiểm tra tranh suất cuối, hủy lặp và khách vãng lai.

**Kết quả cần đạt** · Chỉ một người giữ được suất cuối. Khi xe đó vào bãi, số chỗ trống không giảm thêm. Hủy hoặc hết hạn chỉ trả lại một suất.

**Đối chiếu** · [Kế hoạch Sprint 4](https://github.com/hodong440-droid/smart-parking-system/issues/22). Chưa có bằng chứng nghiệm thu trong tuần.

## Sprint 5 (30/11 - 06/12): Thiết kế luồng tìm bãi trên bản đồ và giữ một suất

[Tài liệu 05](sprints/05.md) · [#5](https://github.com/hodong440-droid/smart-parking-management/issues/5) · Đã đóng

**Mã và hồ sơ** · [Trang chủ](Views/Home/Index.cshtml) · [Bản đồ](wwwroot/js/parking.js) · [Đặt chỗ](Controllers/BookingController.cs)

- **Task 5.1** · Thiết kế thẻ bãi gồm giá, địa chỉ và số suất còn lại.
- **Task 5.2** · Mô tả liên kết giữa danh sách, ghim cổng và chỉ đường.
- **Task 5.3** · Lập ca kiểm tra khi mất GPS, mất nền bản đồ hoặc hết suất.

**Kết quả cần đạt** · Tài xế chọn được bãi từ danh sách hoặc bản đồ, thấy hạn giữ trước khi xác nhận. Nếu thiếu tuyến đường thì vẫn xem được địa chỉ và bảng giá.

**Đối chiếu** · [Kế hoạch Sprint 5](https://github.com/hodong440-droid/smart-parking-system/issues/27). Chưa có bằng chứng nghiệm thu trong tuần.

## Sprint 6 (07/12 - 13/12): Đối chiếu bản MVC quản trị và vận hành cổng

[Tài liệu 06](sprints/06.md) · [#6](https://github.com/hodong440-droid/smart-parking-management/issues/6) · Đã đóng

**Mã và hồ sơ** · [Quản trị](Controllers/AdminController.cs) · [Chủ bãi](Controllers/OwnerController.cs) · [Cổng](Controllers/StaffController.cs) · [Tính phí](Services/PricingService.cs)

- **Task 6.1** · Đối chiếu màn hình đăng nhập và ba khu vực theo vai trò.
- **Task 6.2** · Kiểm tra trong mã cách lọc lượt theo bãi và ghi giờ vào, ra.
- **Task 6.3** · Xác định nơi tính tiền và lưu giao dịch của lượt gửi.

**Kết quả cần đạt** · Sau khi đăng nhập, mỗi vai trò có màn hình riêng. Nhân viên thấy xe tại bãi mình và phân biệt xe đang gửi với xe đã trả phí nhưng chưa rời bãi.

**Đối chiếu** · Mốc mã tham chiếu 3e55068 ngày 12/12 trong dự án nền. Phạm vi đối chiếu gồm Views/Admin, Views/Owner, Views/Staff, Controllers/StaffController.cs, Models/Entities.cs và Services/PricingService.cs. Đây là rà soát mã, chưa xác nhận chạy thử thực địa.

## Sprint 7–9 và kiểm chứng thực địa

Xem [danh sách Task, ước lượng, phụ thuộc và tiêu chí nghiệm thu](PROJECT_PLAN.md) cho phần còn lại.
