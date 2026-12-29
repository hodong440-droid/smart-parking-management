# SmartParking

Website quản lý nhiều bãi ô tô bằng ASP.NET Core MVC, EF Core và SQL Server. [Kiến trúc](sprints/03.md) · [Dữ liệu](sprints/ERD.md).

## Chạy trên máy phát triển

Dùng .NET SDK 10.0.405, SQL Server và dotnet-ef 10.0.8. Chạy PowerShell từ thư mục có `SmartParking.csproj`. Cấu hình riêng trong `appsettings.Development.json` đã được Git bỏ qua. Nếu máy đã có cấu hình, kiểm tra tên database trước khi chạy migration. Có thể dùng biến môi trường như ví dụ dưới đây trong cửa sổ PowerShell hiện tại.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=SmartParking_Local;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true'
$env:Simulation__Enabled = 'false'
$env:SMARTPARKING_SEED_ADMIN = 'MatKhauQuanTri8KyTu!'
dotnet restore
dotnet ef database update
dotnet run --launch-profile http -- --seed-demo
Remove-Item Env:SMARTPARKING_SEED_ADMIN -ErrorAction SilentlyContinue
dotnet watch --non-interactive run --launch-profile http
```

### Cài mới bằng tệp SQL có sẵn

Tệp [`database/SmartParking.sql`](database/SmartParking.sql) tạo đầy đủ cấu trúc D24 (19 bảng nghiệp vụ, 21 migration, 27 khóa ngoại và 10 CHECK). Tệp chỉ chứa cấu trúc và lịch sử migration, **không chứa dữ liệu khách, mật khẩu, ảnh biển số hoặc bản sao SQL Local**. Chỉ chạy một lần trên database mới, trống; không chạy trên cơ sở dữ liệu đang sử dụng. Khi nâng cấp bản đã cài, dùng `dotnet ef database update` thay vì nhập lại tệp.

Ví dụ tạo database trên máy mới, dùng PowerShell ở thư mục mã nguồn (cần SQL Server Express và `sqlcmd`):

```powershell
sqlcmd -S '.\SQLEXPRESS' -E -C -b -d master -Q "CREATE DATABASE [SmartParking_Local]"
# Chỉ tiếp tục nếu lệnh tạo mới thành công; không dùng database đã tồn tại.
sqlcmd -S '.\SQLEXPRESS' -E -C -b -d SmartParking_Local -f 65001 -i .\database\SmartParking.sql
# Nếu lệnh nhập SQL thành công, thiết lập biến môi trường như phần trên,
# đổi mật khẩu quản trị mẫu theo ý mình và chạy:
dotnet run --launch-profile http -- --seed-demo
# Trên database vừa tạo, chuyển toàn bộ bãi mẫu sang quản lý theo lượt cổng:
dotnet run --launch-profile http -- --gate-only-apply --expected-db=SmartParking_Local --confirm-local-gate-only
Remove-Item Env:SMARTPARKING_SEED_ADMIN -ErrorAction SilentlyContinue
```

Nếu dùng SQL Server Management Studio, tạo database trống, chọn đúng database rồi mở tệp SQL và chạy. Không cần chạy lại `dotnet ef database update` cho phiên bản D24 sau khi nhập thành công. Dữ liệu mẫu được tạo bởi `--seed-demo`, không phải dữ liệu từ máy của tác giả. Sau khi cài, dùng `start.ps1` theo hướng dẫn bên dưới để chạy cả web và AI.

Mở [trang chủ](http://localhost:5075). Nhấn Ctrl+C tại terminal đã chạy lệnh để dừng. Ứng dụng không tự cập nhật cấu trúc, tạo bãi hoặc nạp lại tài khoản khi khởi động.

Trên database phát triển `SmartParking_Local` (cổng `5075`), giữ `Simulation__Enabled = 'false'`. Khi chạy `--seed-demo` lần đầu trên database trống kèm `SMARTPARKING_SEED_ADMIN` (8–128 ký tự), hệ thống khởi tạo 3 bãi mẫu, các vai trò và đủ hồ sơ camera cổng vào/ra (`VINH-01..03 IN/OUT`). Đăng nhập bằng `admin@smartparking.vn`, cấp lại mật khẩu chủ bãi trong chi tiết từng bãi; chủ bãi cấp lại mật khẩu cho nhân viên trong mục Nhân viên (các tài khoản mẫu ngoài admin khởi tạo với mật khẩu ngẫu nhiên).

Tài khoản đã có giữ mật khẩu cũ và được nâng cấp định dạng khi đăng nhập thành công. Nên đổi mật khẩu mẫu trong Hồ sơ. Quản trị viên và chủ bãi xem [nhật ký](http://localhost:5075/Audit) theo quyền.

### Mô phỏng xe vào và ra (chỉ trong môi trường kiểm thử tự động `SP_TEST_DB`)

Theo chính sách bảo vệ dữ liệu của `SimulationGate`, chế độ **Mô phỏng cổng** và **Lộ trình mẫu** chỉ được kích hoạt trên database kiểm thử tạm `SmartParking_Test_P23_*` khớp đúng biến `SP_TEST_DB`, chạy ở `Development`, có `Simulation__Enabled = 'true'` ngay từ lúc `--seed-demo` trên database trống để ghi dấu `SmartParking.Simulation`. Không kích hoạt trên `SmartParking_Local`, `SmartParking_Dev` hay `SmartParkingDB`.

- **Tình huống mẫu có sẵn khi `--seed-demo` mặc định:** Bãi 1 có 1 lượt mẫu `30A99999` (vào > 24 giờ, minh họa cảnh báo **Kiểm tra xe ở lâu**) và 1 lượt lịch sử `37A56789` (`50.000đ` chưa gắn `PaymentTransactions`, minh họa phát hiện **chênh lệch chứng từ +50.000đ** trong đối soát Chủ bãi).
- **Lưu ý D07:** Hệ thống chỉ phục vụ **phần mềm demo đồ án**; không nghiệm thu kết nối camera IP, barie, cảm biến vật lý hoặc định vị thực địa. Nguồn ảnh HTTP chỉ xem thử; dùng video tại hai cổng hoặc ảnh/video/webcam để đối chiếu thủ công. Không dùng camera trong bãi. Thanh toán/OTP/cọc đều mô phỏng.

Khi chạy trên bộ kiểm thử mô phỏng (`tests/Acceptance/run.ps1 -Suite simulation|rehearsal|restore|defense`), quản trị viên mở **Mô phỏng cổng**, chọn bãi mẫu đang mở và kịch bản. Chọn ×1, ×5 hoặc ×10 để phát mỗi 5 giây, 1 giây hoặc 0,5 giây. Tốc độ phát không thay đổi đồng hồ tính phí. Nếu có phí, nhân viên xử lý tại cổng rồi quản trị chọn **Tiếp tục**.

| Kịch bản | Diễn biến cần quan sát |
|---|---|
| Xe vào và ra | Ba xe vào lần lượt rồi ra theo thứ tự đến. |
| Gửi xe 1, 3 hoặc 24 giờ | Xe mẫu vào, hệ thống tính phí tại mốc đã chọn theo giá của bãi và tạm dừng. Nhân viên nhập biển hiển thị, chọn **Kiểm tra xe ra**, thu đúng khoản báo giá. Quản trị chọn **Tiếp tục** để hoàn tất xe ra. |
| Quá hạn giữ chỗ và mất cọc | Tạo một suất có cọc, chuyển riêng suất mẫu qua hạn và kiểm tra cọc bị mất, chỗ được trả lại. Chọn ×1 để dễ quan sát. |
| Lấp đầy bãi | Nhận đủ số xe tương ứng với chỗ trống ban đầu, tối đa 100. Quan sát **Hết chỗ**, sau đó chọn **Khôi phục lần này** trước khi chạy kịch bản khác. |
| Giờ cao điểm | Tối đa 10 xe vào rồi ra. Thử ngắt mạng riêng màn hình nhân viên, nối lại và kiểm tra số xe đang gửi. |
| Hai khách tranh suất cuối | Khi còn một chỗ, hai yêu cầu đặt chạy đồng thời. Chỉ một suất được giữ và chuyển thành lượt xe. Chọn bãi có 1–100 chỗ trống, còn mở ít nhất 10 phút. |
| Đối chiếu biển số | OCR giả lập đọc 37D97007 ở cổng ra. Kiểm tra lại biển lúc vào 37D97001 và bấm xác nhận. |
| Tạm khóa bãi | Chọn bãi chưa có suất giữ. Xe vào, bãi tạm khóa, xe ra rồi bãi mở lại. |

Dùng các hồ sơ trình duyệt riêng cho khách, nhân viên và quản trị để tách tài khoản. Đối chiếu số chỗ trên trang khách, số xe và tiền thu tại cổng với bảng tổng quan quản trị. Kết quả OCR mẫu chỉ dùng để minh họa quy trình.

Đóng tab vẫn giữ kịch bản chạy trên máy chủ. Chọn **Tạm dừng** trước khi rời màn hình. Khởi động lại ứng dụng sẽ mất tiến độ phát, các lượt đã ghi vẫn còn trong SQL. Sau buổi diễn tập, dừng ứng dụng và đóng cửa sổ PowerShell riêng trước khi quay lại cấu hình phát triển.

### Khôi phục một lần diễn tập

Trong **Mô phỏng cổng**, chờ chạy xong hoặc tạm dừng. Chọn **Khôi phục theo mã lần chạy**, nhập mã đã lưu hoặc chọn **Dùng mã hiện tại**. Kiểm tra mã trước khi xác nhận. Thao tác xóa các lượt, suất giữ, dữ liệu cổng và giao dịch mẫu gắn với lần chạy trong database riêng. Mã xe, cấu hình bãi và nhật ký kiểm toán vẫn còn.

Nếu bãi bị khóa, xử lý sự cố và mở lại bãi theo quy trình quản trị trước. Không khôi phục bằng ghi chú tự nhập hoặc mã cũ thiếu dấu nguồn trong nhật ký. Chức năng này dành cho một máy chủ demo. Hãy lưu mã trước khi khởi động lại.

## Giao diện theo vai trò

| Đường dẫn | Nội dung chính |
|---|---|
| `/` | Tìm bãi, bản đồ, đặt chỗ, tra mã và phí |
| `/Reservations` | Lịch sử đặt chỗ và cọc theo phạm vi tài khoản nội bộ; Admin không xem biển |
| `/Account/Login` | Đăng nhập nội bộ, chuyển theo quyền của tài khoản |
| `/Owner` | Doanh thu, hoạt động bãi, nhân viên và gói dịch vụ |
| `/Staff` | Giám sát và đối chiếu thủ công lượt gửi, camera |
| `/Staff/AutoGate` | Hai camera IN/OUT, barie mô phỏng và thu phí tự động theo lượt |
| `/Admin` | Thống kê hệ thống, duyệt bãi, tài khoản, gói và nhật ký |

Trang công khai dùng `_PublicNav`. Trang đăng nhập có bố cục độc lập. Các trang nội bộ dùng `_DashboardNav` với danh sách mục theo vai trò, bao gồm hồ sơ và đăng xuất. Trên điện thoại, mở menu từ góc trái. Quyền truy cập được kiểm tra ở máy chủ.

## Nhận diện cổng tự động D17 (phạm vi demo)

- Đăng nhập nhân viên đúng bãi, mở **Cổng tự động (mô phỏng)**. Chọn camera IN/OUT đã khai báo ONLINE; tải clip MP4/WebM 1,4–120 giây, chọn mốc xe rõ biển, bấm nhận diện. Trình duyệt tách hai JPEG khác nhau; máy chủ yêu cầu hai kết quả một biển ô tô giống nhau, ≥85/100. Không gửi video gốc, không mở webcam tự động, không điều khiển barie thật.
- IN: đối chiếu phiếu còn hạn hoặc khách vãng lai, kiểm tra sức chứa dưới khóa SQL rồi ghi giờ vào. Tài xế tự tìm ô; không gán ô. Vãng lai có thể nhập SĐT tại cổng nếu muốn tra phí web.
- OUT: đọc lại biển, tìm lượt hiện hành, tính phí theo giờ từ lúc vào; cọc được đối trừ một lần. Chốt báo giá trong 5 phút; quá hạn tính lại theo chính sách lượt. Chưa đủ tiền thì barie đóng; thu mô phỏng tại cổng hoặc khách tra phí OTP/thanh toán web rồi bấm kiểm tra lại. Khi đủ tiền, ghi nhận xe qua OUT mô phỏng một lần và trả suất. Khung không đủ tin cậy, camera offline hay sai bãi: dùng màn hình đối chiếu thủ công bên dưới.
- Sau khi nạp dữ liệu mẫu trên database **mới**, dùng `--gate-only-preview --expected-db=<tên DB>` để đối chiếu, sau đó `--gate-only-apply --expected-db=<tên DB>` trên DB thử; Local chỉ với sao lưu/duyệt và cờ `--confirm-local-gate-only`. Lệnh chuyển đổi không xóa bản đồ, ROI hay dữ liệu lượt/tiền, chỉ ngừng sử dụng cấu hình cũ. Không chạy seed lại database đang làm việc.

## Nhận diện thủ công tại cổng (ngoại lệ)

1. Đăng nhập nhân viên, mở **Điều hành cổng → Tiếp nhận ô tô**. Từ trang Camera có thể chọn **Nhận diện tại cổng**.
2. Chọn một nguồn để đọc biển số.
   - **Webcam** · Bật webcam rồi chụp hoặc chọn đọc liên tục. Kiểm tra biển được đề xuất trước khi dùng.
   - **Ảnh** · Chọn JPG, PNG, WebP tối đa 15 MB hoặc bấm **Thử ảnh mẫu**. Nếu đọc được, hệ thống điền biển vào phiếu.
   - **Video** · Chọn MP4 hoặc WebM tối đa 200 MB. **Quét video** lấy tối đa 60 khung. Chọn **Dùng biển** tại mốc phù hợp để đọc lại khung đó và điền vào phiếu. Hoặc tua đến đoạn cần xem và chọn **Đọc khung hiện tại**.
3. Để báo cáo, chọn **Tải CSV** trước khi đổi nguồn hoặc xác nhận. Khi chỉ thử, chọn **Xóa kết quả**. Điểm OCR và số khung đọc được không thể hiện độ chính xác thực địa.
4. Để ghi lượt, đối chiếu biển và ảnh với xe. Nếu phải sửa biển, nhập lý do. Chọn **Xác nhận xe vào** hoặc **Kiểm tra xe ra** và xác nhận sau khi hoàn tất đối chiếu, thanh toán.

Chọn tệp, quét, điền biển hoặc tải CSV không ghi lượt hay nhật ký nhận diện. Khi xác nhận thành công, hệ thống lưu kết quả OCR cùng biển đã kiểm tra. Chỉ lưu ảnh vào khi khách đồng ý và nhân viên đánh dấu lưu ảnh. Với video, chỉ khung đã chọn được dùng làm ảnh. Hệ thống xóa ảnh vào khi xe ra, không lưu video hay ảnh ra.

### Khởi động & dừng một lệnh (`start.ps1` / `stop.ps1`)

Từ thư mục gốc dự án (`SmartParking.csproj`):

```powershell
# Khởi động web (127.0.0.1:5075) kèm Python ANPR (127.0.0.1:8001) từ venv riêng
# Mặc định Otp:DemoEnabled=false (tắt OTP mô phỏng). Thêm -EnableDemoOtp nếu cần trình diễn OTP cục bộ ở Development:
powershell -ExecutionPolicy Bypass -File .\start.ps1 -EnableDemoOtp

# Dừng chỉ các tiến trình do start.ps1 sở hữu (kiểm tra PID + StartTimeTicks + mutex dùng chung)
powershell -ExecutionPolicy Bypass -File .\stop.ps1
```

- Tự kiểm tra `bin/Release/net10.0/SmartParking.exe`: nếu thiếu hoặc cũ hơn mã nguồn thì **tự build Release** (dừng rõ ràng nếu build lỗi, không tự migrate hay seed DB).
- Dùng khóa OS Mutex dùng chung giữa `start.ps1`/`stop.ps1` theo cổng chống race/mở trùng; xác thực ancestry cây tiến trình con thực sự listen cổng (`PID + StartTimeTicks` chống PID reuse và chặn foreign listener race).
- Không tự mở trùng nếu tiến trình đã chạy, không dừng tiến trình ngoài nếu cổng bị chiếm hoặc `StartTimeTicks` không khớp (chống PID reuse).
- Nếu Python ANPR không sẵn sàng hoặc chưa có venv (hoặc thêm `-SkipAnpr`), web vẫn khởi động bình thường với **`Tesseract.js` cục bộ** (`Anpr__Enabled=false`).
- Tệp trạng thái `.run/smartparking.json` đã được `.gitignore` loại trừ. Chạy độc lập bằng `dotnet run` vẫn hoạt động bình thường.

### Chế độ nhận diện nâng cao (Python FastAPI · YOLO ONNX + PaddleOCR)

Mặc định cờ `Anpr:Enabled` là **`false`** (trình duyệt chạy trực tiếp `Tesseract.js` cục bộ, không gọi dịch vụ Python). Khi cần bật nhận diện nâng cao qua dịch vụ loopback `127.0.0.1:8001` (hỗ trợ tốt hơn biển nghiêng, biển 2 dòng và ảnh mờ, tự động chuyển về `Tesseract.js (dự phòng)` nếu dịch vụ Python dừng):

1. Khởi chạy cả hai bằng `.\start.ps1` ở trên, hoặc chạy riêng dịch vụ Python (môi trường ảo `anpr_service\.venv`, xem [anpr_service/README.md](anpr_service/README.md)):
   ```powershell
   $env:ANPR_HOST = '127.0.0.1'
   $env:ANPR_PORT = '8001'
   & "anpr_service\.venv\Scripts\python.exe" -m anpr_service.app
   ```
2. Khởi chạy ứng dụng C# với cờ `Anpr__Enabled = 'true'` (chỉ nhận URL loopback cố định `127.0.0.1`/`localhost`; toàn bộ đường browser → C# → Python đều dùng **raw binary stream giới hạn `<= 4 MB`**, không spool file tạm ra đĩa):
   ```powershell
   $env:Anpr__Enabled = 'true'
   $env:Anpr__BaseUrl = 'http://127.0.0.1:8001'
   ```
3. Chi tiết kiến trúc, phiên bản gói ghim, giấy phép trọng số `.onnx` và quy trình tắt/rollback xem tại [anpr_service/README.md](anpr_service/README.md).

## Kịch bản demo

1. Khách tìm bãi trên bản chính `SmartParking_Local` (`http://localhost:5075`) chọn **Dùng vị trí xe** (hoặc trong môi trường kiểm thử `SP_TEST_DB` chọn **Lộ trình mẫu**), tìm bãi còn chỗ trong 5 km và 15 phút lái xe, giữ suất bằng biển số, OTP và xác nhận cọc mô phỏng 10.000đ; giữ 30 phút từ lúc xác nhận. Hủy trước hạn hoàn cọc, quá hạn không tới mất cọc, bãi tạm đóng hoàn cọc; khách tới đúng hạn được đối trừ vào phí. **Tra đặt chỗ** khôi phục mã và trạng thái cọc gần đây. Sau khi lấy OTP, chờ 30 giây trước khi yêu cầu mã khác cho cùng số.
2. Tại cổng, nhân viên bãi tương ứng kiểm tra biển từ webcam, ảnh, video hoặc nhập tay. Xác nhận xe vào, hệ thống tự khớp suất. Với khách vãng lai, chỉ nhập số nếu khách muốn tra phí trên web. Ảnh cần sự đồng ý để lưu tạm đến khi xe ra.
3. Khách có số đã liên kết mở **Tra phí và thanh toán**, nhập biển, số và OTP mới. Có thể xem ô và thanh toán mô phỏng khi có phí. Đóng cửa sổ để kết thúc quyền xem.
4. Nhân viên chọn **Kiểm tra xe ra**. Nếu có phí, kiểm tra khoản đã nhận trước khi ghi thu tại cổng. Kiểm tra lại biển, ảnh nếu có và xe thực tế, rồi xác nhận ra. Chỉ lúc này sức chứa mới tăng.
5. Chủ bãi chỉnh sức chứa và vị trí cổng trong **Bãi đỗ & Hạ tầng**. Chỉ chuyển từ cổng mẫu sang định vị sau khi xác thực tọa độ. Nền bản đồ, tìm địa chỉ và tính đường thật cần Internet. OCR dùng thư viện cục bộ; không công bố sơ đồ trạng thái ô cũ.

## Cấu hình khi triển khai

Ngoài Development, cookie đăng nhập chỉ được gửi qua HTTPS. Đăng nhập giới hạn 30 yêu cầu mỗi phút theo địa chỉ IP, tính cả lần thành công. Khi đặt sau reverse proxy, cần kiểm tra địa chỉ IP và giao thức mà ứng dụng nhận được trước khi vận hành. Các máy dùng chung IP có thể dùng chung hạn mức đăng nhập. Hạn mức đọc biển số áp dụng theo tài khoản đã xác thực.

Ứng dụng dùng cho đồ án trên localhost. Không đưa tài khoản mẫu hoặc chế độ Development lên máy chủ công khai. Production chưa có cổng thu cọc trực tuyến. Chức năng đặt mới và thanh toán mô phỏng chỉ hoạt động trong Development.

### Kiểm tra cấu hình trước khi chạy

Trong môi trường Production của bản đã publish, chạy `dotnet SmartParking.dll --check-production`. Lệnh chỉ kiểm tra các mục cấu hình, không mở cổng, kết nối SQL hoặc gửi tin. Mã thoát 2 cho biết còn mục cần xử lý. Mã 0 không xác nhận nhà cung cấp đã hoạt động. Đây là bước kiểm tra riêng, không tự chạy khi khởi động.

- Đặt `AllowedHosts` theo tên miền được phục vụ và `ConnectionStrings__DefaultConnection` cho SQL riêng. Tắt `Otp__DemoEnabled` và `Simulation__Enabled`. Cấp các khóa độc lập `Security__PhoneKey`, `Security__GateApiKey`, `Security__WebhookSecret` qua kho bí mật ngoài Git. Giữ ổn định khóa điện thoại để tra cứu được dữ liệu cũ.
- Cổng SMS nhận POST HTTPS tại `Otp__Endpoint`, không chuyển hướng, xác thực Bearer bằng `Otp__Token`. Nội dung JSON gồm `phone` dạng +84, `otp` dạng chuỗi và `expiresInSeconds`. Cổng phải trả 2xx chỉ khi chấp nhận tin. Nếu nhà cung cấp dùng định dạng khác, cần bộ chuyển đổi. Thời gian chờ 10 giây. OTP nằm trong bộ nhớ của một tiến trình web, mã đang chờ sẽ mất khi khởi động lại.
- Ngoài Development, thu nhật ký JSON từ stdout bằng dịch vụ vận hành máy chủ, giới hạn quyền đọc và đặt thời hạn lưu. Tra lỗi bằng mã yêu cầu trên trang lỗi. Các sự kiện gửi SMS và góp ý chỉ ghi loại lỗi hoặc mã HTTP và mã yêu cầu. Không bật ghi nội dung yêu cầu hay giá trị tham số SQL chứa thông tin khách.

### Sao lưu SQL Express trên máy phát triển

Chạy `pwsh -NoProfile -File ./backup-local.ps1` từ thư mục dự án bằng tài khoản có quyền sao lưu và xác minh. Lệnh dùng `sqlcmd` và xác thực Windows cho `.\SQLEXPRESS`, chỉ sao lưu `SmartParking_Local` vào tệp mới ở thư mục Backup mặc định của SQL Server. Kiểm tra đường dẫn VerifiedBackup sau khi hoàn thành. Bảo vệ tệp như dữ liệu gốc và không đưa vào Git.

Script dùng [COPY_ONLY](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/copy-only-backups-sql-server) và [RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql) với checksum. Chưa có lịch tự động hoặc chính sách xóa bản cũ. Cần thử khôi phục trên môi trường tách biệt trước khi dựa vào bản sao để phục hồi.

### Nhận góp ý qua email

Đặt `Feedback__Recipient` bằng địa chỉ nhận góp ý trước khi khởi động web. Khi chưa cấu hình địa chỉ hợp lệ, nút Góp ý được ẩn. Nếu chỉ có địa chỉ nhận, khách chọn Gmail hoặc ứng dụng email rồi tự gửi thư. Địa chỉ nhận sẽ hiển thị cho khách.

Để gửi trực tiếp từ website, cấu hình thêm `Feedback__Sender` và `Feedback__AppPassword` cho tài khoản Gmail gửi thư. Lưu mật khẩu ứng dụng trong kho bí mật hoặc biến môi trường riêng của tiến trình web, không ghi vào Git. Máy chủ dùng SMTP với STARTTLS trên cổng 587. Nếu không xác nhận được kết quả gửi, biểu mẫu giữ nội dung và cho phép chuyển sang ứng dụng email.

## Nguồn và ghi công

Phát triển từ [SmartParking của flvohuy-a11y](https://github.com/flvohuy-a11y/SmartParking/tree/0f923b77a4eeb73a0b7f4c917f7f18e45800bb7e), tác giả bản nền **SmartParking Dev**. Hồ Sỹ Đông thực hiện phần mở rộng đồ án.

[Thư viện và giấy phép đi kèm](wwwroot/lib)

<details>
<summary>Nguồn ảnh minh họa trên website</summary>

Ảnh công khai trên Unsplash theo [giấy phép Unsplash](https://unsplash.com/license), tải ngày 15/12/2026 và phục vụ từ wwwroot/images. Đây là hình minh họa, chưa phải ảnh khảo sát tại Vinh.

- [parking-aerial.jpg](https://unsplash.com/photos/an-aerial-view-of-a-parking-lot-with-cars-parked-in-it-FS0JHdxsQHc)
- [garage.jpg](https://unsplash.com/photos/empty-underground-parking-garage-with-cars-visible-2eWQJJ0CThw)
- [garage-entry.jpg](https://unsplash.com/photos/cars-parked-in-a-dimly-lit-underground-parking-garage-XNw1SyfHw9o)
- [parking-open.jpg](https://unsplash.com/photos/aerial-view-of-a-parking-lot-filled-with-cars-9Be9zl05K1k)

</details>

### Bản đồ và mô hình 3D
- Mở Bản đồ, chọn 3D để xem nền phố nghiêng, xoay/phóng to/chọn tên bãi; chọn 2D để chỉ đường và chọn điểm đi. Góc nhìn phố dùng tile Internet hiện có, không dựng hình tòa nhà.
- Bản đồ khu vực vẫn hiển thị các bãi. D17 không mở sơ đồ từng ô vì không giám sát ô; dữ liệu CAD/3D cũ chỉ lưu lịch sử, không coi là trạng thái hiện thời.
