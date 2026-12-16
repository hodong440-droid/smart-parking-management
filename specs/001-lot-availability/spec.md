# 001 · Tìm bãi và xem số chỗ có thể nhận thêm

**Đang nghiệm thu bản demo** · 15/12/2026 · [Kết quả kiểm tra](../acceptance-register.md)

**Mục tiêu** — Khách chưa đăng nhập có thể tìm đúng bãi và biết bãi có thể nhận thêm xe hay không. Chủ bãi có thể vận hành bãi thường mà không phải tự tạo sơ đồ giả.

## Tình huống sử dụng và nghiệm thu

### P1 · Khách tìm bãi trên bản đồ

Khách chọn điểm đến hoặc nhập tên, địa chỉ bãi. Danh sách và bản đồ cùng hiển thị các bãi phù hợp, giá, giờ mở cửa và khả năng nhận xe.

- **AC-01** · Khi có hai bãi đã duyệt và một bãi chờ duyệt, chỉ hai bãi đã duyệt được công khai. Ẩn một bãi không làm dịch điểm ghim bãi còn lại.
- **AC-02** · Khi khách từ chối GPS, vẫn tìm được bãi theo địa điểm. Bãi thiếu tọa độ có thông báo và không chỉ đường đến vị trí mẫu.
- **AC-03** · Khi hệ thống chưa xác định được số chỗ, hiển thị “Đang xác minh”. Phân biệt với “Hết chỗ”, “Đã đóng cửa” và “Còn chỗ”. Không xác nhận giữ chỗ dựa trên dữ liệu chưa xác minh.

### P1 · Chủ bãi thường quản lý theo tổng lượt

Chủ bãi khai báo sức chứa và vị trí cổng, không phải nộp sơ đồ. Nhân viên ghi nhận xe qua cổng. Số xe trong bãi gồm cả xe đã trả phí còn chờ ra.

- **AC-04** · Bãi có 20 chỗ sử dụng được, 12 xe chưa trả, 2 xe đã trả chưa ra và 3 suất đang giữ có hiệu lực ngay. Có thể nhận thêm 3 xe vãng lai.
- **AC-05** · Một khách trong 3 suất giữ đến và được xác nhận vào. Có 15 xe trong bãi và 2 suất còn giữ. Vẫn nhận thêm được 3 xe. Khi một xe ra, tăng lên 4. Nhận lại cùng sự kiện xe ra vẫn là 4.
- **AC-06** · Bãi đầy không nhận thêm xe vãng lai. Khách có suất giữ còn hiệu lực vẫn được đối chiếu với suất của mình. Nếu sức chứa thực tế thay đổi gây thiếu chỗ, báo nhân viên xử lý thay vì tự hủy hoặc tự xác nhận.

### P1 · Bãi có sơ đồ đối chiếu từng ô

Chủ bãi xem trước sơ đồ. Nhân viên biết xe đang ở ô nào hoặc lượt nào chưa được gán ô. Khách chỉ được hướng tới vị trí có thể sử dụng.

- **AC-07** · Trong 10 ô có 3 ô có xe, 1 bảo trì và 1 ô bị cô lập. Nếu các nhóm không trùng nhau thì có 5 ô trống tiếp cận được. Có 2 suất giữ tại bãi, chưa gán vào ô nào, không còn xe chờ gán. Bãi nhận thêm được 3 xe vãng lai.
- **AC-08** · Một xe vãng lai đã vào nhưng đang tìm ô. Nếu chưa có ô nào trừ cho xe đó, số chỗ giảm từ 3 xuống 2. Gán xe đó vào ô trống vẫn còn 2. Khi chưa xác định xe có trùng với ô báo bận hay không, đánh dấu cần đối chiếu.
- **AC-09** · Sơ đồ có ô ngoài biên hoặc tầng thiếu đường nối phải báo vị trí lỗi. Nhập lại sơ đồ lỗi không làm thay đổi sơ đồ đang dùng. Không tự thêm tầng khi khởi động lại.
- **AC-10** · Nhân viên chỉ được sửa trạng thái ở bãi được phân công. Nhân viên không thể biến ô bảo trì thành ô trống bằng thao tác đánh dấu xe.

## Quy tắc đề xuất

1. Mỗi bãi khai báo rõ chế độ quản lý. Bãi có sơ đồ bị lỗi không được chuyển ngầm sang sức chứa mặc định 50.
2. Bản đồ dùng tọa độ đã xác nhận của cổng. Màn hình công khai, nhân viên, chủ bãi và quản trị viên dùng chung kết quả tính sức chứa tại cùng thời điểm. Tách ô bảo trì khỏi ô có xe.
3. Mỗi xe hoặc suất giữ chỉ trừ một lần. Trạng thái xem trên bản đồ là thông tin tại thời điểm cập nhật. Khi có yêu cầu nhận xe hoặc giữ chỗ phải kiểm tra lại. Nếu hai khách cùng yêu cầu suất cuối, chỉ một người được xác nhận.
4. Suất giữ có hiệu lực ngay theo [đặc tả 002](../002-nearby-reservation/spec.md). Khách giữ một suất tại bãi. Bãi có sơ đồ gợi ý ô trống khi xe đến. Số ô trống trên sơ đồ có thể cao hơn số xe vãng lai được nhận, cần phân biệt hai con số.
5. Không giải phóng chỗ do khách vừa trả tiền hay do lượt gửi vượt 24 giờ. Đề xuất giữ đến khi xe ra hoặc có xử lý ngoại lệ được ghi nhận. Quy tắc giá qua đêm cần chủ dự án xác nhận riêng.

## Ranh giới của phần 001

Phần này cung cấp kết quả tìm kiếm và sức chứa. Sức chứa dùng chung với đặt chỗ (002), nhận xe (006) và thu phí (008). Không đưa chỉ số từ dữ liệu mẫu lên bản đồ như số liệu đã xác minh.

## Tiêu chí hoàn thành

- Ba bãi kiểm thử gồm bãi thường, bãi có sơ đồ hợp lệ và bãi có sơ đồ lỗi. Kiểm tra thêm bãi chưa duyệt và bãi bị tạm khóa.
- Kết quả các tình huống AC-01 đến AC-10 được ghi lại. Số chỗ không âm, không vượt sức chứa và không phụ thuộc thứ tự hiển thị bãi.
- Kiểm thử lại dữ liệu tương đương bãi số 1 trong báo cáo ngày 15/12/2026. Không công bố 25 ô trống trên tầng không có đường lên.
- Khởi động lại hai lần không thay đổi bản đồ, số tầng, tài khoản hoặc gói. Không sửa dữ liệu gốc trong quá trình nghiệm thu.

## Trang chủ dành cho khách

Khách xem bảng giá theo bãi đã duyệt, giờ mở cửa, hướng dẫn, câu hỏi thường gặp và trang giới thiệu. Liên hệ qua địa chỉ bãi và nhân viên tại cổng. Không xuất số cá nhân của chủ bãi hoặc hotline giả. Ảnh minh họa không xác nhận tình trạng thực tế. Trên máy tính, khách có thể xem trang chủ ở chiều rộng điện thoại rồi quay lại, không làm mất tìm kiếm.

## Giai đoạn A · 16/12/2026

Trang chủ, bản đồ và bảng giá dùng trạng thái do HomeController trả về. Kiểm tra định kỳ 30 giây khi trang hiển thị. Xem [A3](../phase-a.md).
