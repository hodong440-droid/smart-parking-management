# Dịch vụ Nhận diện Biển số Nâng cao (Python ANPR · YOLO ONNX + PaddleOCR)

Tài liệu kiến trúc, cài đặt, vận hành, giấy phép mô hình và quy trình bật/tắt/rollback cho dịch vụ nhận diện biển số ô tô kết nối với **SmartParking ASP.NET Core MVC**.

---

## 1. Kiến trúc tổng thể

```
Trình duyệt nhân viên cổng (/Staff)
  └─ PlateReader.inspectFrame (Ảnh / Video / Webcam dùng chung 1 hàng đợi tuần tự)
       ├─ Khi Anpr:Enabled = false (mặc định an toàn):
       │    └─ Không gọi mạng backend -> chạy trực tiếp PlateRegion + Tesseract.js cục bộ
       └─ Khi Anpr:Enabled = true:
            └─ POST /Staff/RecognizePlate?expectedLotId=<id> (Same-Origin C#, Raw binary stream image/png|jpeg|webp <= 4 MB không multipart/spool đĩa, Role=STAFF, header RequestVerificationToken, kiểm tra đúng bãi trực)
                 └─ AnprClient (chống SSRF: khóa cứng loopback 127.0.0.1/localhost, tắt redirect/proxy, kiểm tra magic-bytes PNG/JPEG/WebP, giới hạn <= 4 MB, timeout)
                      ├─ HTTP 200 từ FastAPI (127.0.0.1:8001/v1/anpr/read — bounded admission trước đọc body/decode, luồng raw binary <= 4 MB không spool multipart ra đĩa; giữ slot semaphore + admission count cho đến khi worker thread thực sự kết thúc kể cả khi timeout/cancel):
                      │    └─ Trả về status (ok | none | multiple | low_confidence), bbox, plate chuẩn hóa, detect_confidence, ocr_confidence, engine thực tế, latency_ms
                      └─ Dịch vụ Python tắt / timeout / HTTP 5xx:
                           └─ Tự động fallback về Tesseract.js trên trình duyệt, hiển thị rõ nhãn "Tesseract.js (dự phòng)"
```

### Nguyên tắc an toàn và nghiệp vụ được giữ nguyên
- **Stateless 100%:** Dịch vụ Python chỉ đọc byte ảnh trong RAM, không ghi đĩa, không kết nối SQL Server, không gửi ảnh ra Internet.
- **Không tự động cho xe vào/ra:** Vẫn bắt buộc nhân viên xác nhận tại cổng (`#allow-entry`, `#inspect`, `#allow-exit`), giữ nguyên đồng thuận **2 khung liên tiếp** khi đọc webcam liên tục và bắt buộc nhập **lý do sửa biển OCR** khi chỉnh tay khác kết quả đọc.
- **Nhãn engine trung thực:** Giao diện chỉ hiển thị `YOLO+PaddleOCR` khi thực sự có detector YOLO ONNX phát hiện khung biển; hiển thị `PaddleOCR` khi chạy `PP-OCRv4` đơn lẻ; hiển thị `Tesseract.js` hoặc `Tesseract.js (dự phòng)` khi chạy cục bộ.

---

## 2. Nguồn mô hình và Giấy phép (License)

| Thành phần | Gói / Định dạng | Giấy phép | Trạng thái & Lưu ý cho Repo Public |
|---|---|---|---|
| **Đọc ký tự & phát hiện dòng chữ (PaddleOCR)** | `paddleocr==2.9.1` + `paddlepaddle==2.6.2` (`PP-OCRv4` English det + rec + angle cls) | **Apache-2.0** | Đã tích hợp đầy đủ, tương thích repo public. Trọng số tự lưu cache ngoài repo (`~/.paddleocr`), không đưa vào Git. |
| **Detector chuyên biển số YOLO (ONNX file)** | `onnxruntime==1.20.1` (`anpr_service/models/plate_yolo.onnx`) | Theo nguồn tệp `.onnx` do người vận hành nạp | **Chỉ nhận `.onnx` chuyên 1 lớp biển số** có giấy phép MIT / Apache-2.0 / BSD. Bộ nạp tự động **từ chối tệp pickle (`.pt`, `.pth`, `.pkl`)** và **từ chối model COCO đa lớp generic (80 lớp)**. Không giữ gói `open-image-models` (upstream YOLOv9 GPL-3.0) hay `python-multipart` trong venv. |
| **OCR dự phòng trình duyệt** | `Tesseract.js` (`wwwroot/lib/plate-ocr/`) | **Apache-2.0** | Luôn sẵn sàng ngoại tuyến khi `Anpr:Enabled=false` hoặc khi dịch vụ Python dừng. |

> **Trạng thái mặc định hiện tại:** Repo chưa đính kèm tệp `anpr_service/models/plate_yolo.onnx` để giữ sạch giấy phép repo public. Khi chạy mặc định (`ANPR_DETECTOR_MODE=auto`), endpoint `/ready` báo rõ `"detector": {"loaded": false, "reason": "missing_verified_yolo_onnx_weights"}` và `"engine": "paddleocr"`. Ngay khi đặt tệp `plate_yolo.onnx` hợp lệ vào `anpr_service/models/`, dịch vụ tự nhận diện 2 tầng và chuyển nhãn sang `yolo-onnx+paddleocr`.

---

## 3. Cài đặt môi trường ảo Python 3.10 (Không đụng Global Python)

Từ thư mục gốc dự án (`SmartParking.csproj`):

```powershell
# 1. Tạo môi trường ảo riêng (đã được loại trừ trong .gitignore và SmartParking.csproj)
py -3.10 -m venv anpr_service\.venv

# 2. Cài đặt đúng phiên bản đã ghim từ PyPI chính thức
& "anpr_service\.venv\Scripts\python.exe" -m pip install --upgrade pip
& "anpr_service\.venv\Scripts\python.exe" -m pip install -r anpr_service\requirements.txt
```

Danh sách phiên bản ghim xem tại [requirements.txt](requirements.txt).

---

## 4. Khởi chạy, Kích hoạt Feature Flag, Tắt và Rollback

### 4.1. Khởi chạy dịch vụ Python ANPR trên Loopback (`127.0.0.1:8001`)

```powershell
$env:ANPR_HOST = '127.0.0.1'
$env:ANPR_PORT = '8001'
# Tùy chọn nếu đã đặt tệp ONNX chuyên biển số đã xác minh giấy phép:
# $env:ANPR_DETECTOR_MODE = 'onnx_file'
# $env:ANPR_YOLO_ONNX_PATH = (Join-Path (Get-Location) 'anpr_service\models\plate_yolo.onnx')

& "anpr_service\.venv\Scripts\python.exe" -m anpr_service.app
```

Kiểm tra trạng thái sẵn sàng:
```powershell
Invoke-RestMethod http://127.0.0.1:8001/health
Invoke-RestMethod http://127.0.0.1:8001/ready
```

### 4.2. Kích hoạt Feature Flag phía ASP.NET Core MVC
Mặc định `Anpr:Enabled` là **`false`** (không gọi sang cổng `8001`). Để bật khi chạy ứng dụng C#:

```powershell
$env:Anpr__Enabled = 'true'
$env:Anpr__BaseUrl = 'http://127.0.0.1:8001'
$env:Anpr__TimeoutMs = '5000'
```
*(Hoặc khai báo trong `appsettings.Development.json` riêng trên máy — tệp này đã được `.gitignore` loại trừ).*

### 4.3. Tắt nhanh / Rollback an toàn
Không có bất kỳ thay đổi schema database nào cho tính năng ANPR. Có 2 mức rollback tức thời:
1. **Rollback mềm (không cần dừng web C#):** Dừng tiến trình Python ở cổng `8001` — giao diện `/Staff` tự động chuyển sang **`Tesseract.js (dự phòng)`** cho mọi thao tác ảnh/video/webcam.
2. **Tắt hẳn proxy ANPR:** Đặt `Anpr__Enabled=false` (hoặc xóa biến môi trường này vì mặc định là `false`) rồi khởi động lại tiến trình web C# khi được phép bảo trì.

---

## 5. Chạy kiểm thử

```powershell
# 1. Unit tests + Real PaddleOCR inference tests (Python)
# Bộ kiểm thử nội bộ không được công bố cùng mã nguồn.

# 2. Kiểm tra quy tắc kiến trúc & chống SSRF C# (114 rules)
node tests\check.cjs
```
