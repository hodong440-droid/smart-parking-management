# 001 · Bản đồ và sức chứa

[Đặc tả](spec.md) · [Công việc](tasks.md) · [Kế hoạch chung](../../PROJECT_PLAN.md)

## Mục tiêu

Khách xem đúng bãi và số suất có thể nhận khi mở trang, kể cả lúc từ chối định vị. Chủ bãi có thể khai báo bãi thường hoặc sơ đồ nhiều tầng.

## Thiết kế

- US1 · HomeController chỉ công bố bãi đã duyệt. Trang chủ và bản đồ dùng tọa độ lưu trên ParkingLots. GET /Home/Capacity trả số suất và tình trạng xác minh. Thiếu vị trí vẫn xem được giá.
- US2 · Bãi thường dùng Capacity trừ lượt PARKING và PAID cùng các suất còn hiệu lực. Chủ bãi khai báo trong Owner/Infrastructure. Chặn giảm sức chứa dưới số đã cam kết.
- US3 · Bãi sơ đồ duyệt theo chiều rộng từ cổng qua đường và dốc nối tầng. Đối chiếu ParkingMapCells với ParkingSessions.SlotId. Chặn nhập lưới lỗi và phân quyền theo bãi.

## Đối chiếu nguyên tắc

Dùng Services/Availability.cs cho cả khách, chủ bãi, quản trị và nhân viên. Giữ nguyên lưới cũ khi chuyển bãi mẫu số 1 sang quản lý theo lượt. Quy tắc giữ suất được chia sẻ với [002](../002-nearby-reservation/spec.md).

## Nghiệm thu

Chạy `dotnet run --project tests/Rules`. So sánh giao diện và API với bãi thường, bãi có sơ đồ và bãi chưa duyệt. Kiểm tra từ chối GPS và tình huống số liệu chưa xác minh. Kết quả chi tiết ở [nhật ký chung](../acceptance-register.md).

## Giao diện khách

Dùng chung danh sách bãi được duyệt, không tải hồ sơ chủ bãi. Dùng container query cho chế độ 414 px trên máy tính, bố cục tự thích ứng trên điện thoại. Giữ bản đồ Leaflet và cơ chế OTP. Giá so sánh theo đơn giá quy đổi mỗi giờ, chưa trừ miễn phí hay áp trần. Kiểm thử [trang công khai](../../tests/Acceptance/home.cjs) với dữ liệu mẫu trên localhost cổng 5177.
