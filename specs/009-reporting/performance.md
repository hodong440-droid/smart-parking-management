# C01 · Hiệu năng SmartParking ngày 17/12/2026

Tại 100 bãi, thời gian trung vị xử lý dashboard chủ bãi giảm 41,4% và đối soát giảm 59,3%. Dashboard đọc ít hơn 36.000 dòng cho mỗi lần tải ở trung vị. Đối soát vẫn là trang tốn thời gian nhất trong mẫu đo. Đây là dữ liệu giả lập trên một máy.

## Phương pháp

So sánh bản gốc [b3332d9](https://github.com/hodong440-droid/smart-parking-management/commit/b3332d9) và bản tối ưu [58e0d7a](https://github.com/hodong440-droid/smart-parking-management/commit/58e0d7a) trên cùng máy AMD 12 luồng logic, SQL Server Express cục bộ, .NET SDK 10.0.405, Node 24.15.0. Mỗi lần dùng một database mới, 3 bãi mẫu gồm hai bãi có sơ đồ, mở rộng bằng bãi đếm lượt. Một chủ quản lý toàn bộ. Mỗi bãi thêm 300 lượt đã hoàn tất trong 30 ngày trước, 10.000đ/lượt. Bãi số 1 có 100 chỗ.

Mỗi quy mô chạy tuần tự 2 vòng làm nóng và 12 vòng đo. Mỗi vòng giữ một suất và nhận một xe vãng lai khác tại bãi 1. Chỉ đo bước xác nhận giữ suất, bỏ qua bước xin OTP. Mỗi lượt xem sơ đồ gọi cùng API làm mới định kỳ cho bãi số 3. Bảng ghi chi phí mỗi lần gọi. Chưa chạy thử nhiều trình duyệt cùng mở sơ đồ liên tục.

- Lệnh SQL đếm theo sự kiện EF Core. Dòng là SelectRows của SqlClient trả về ứng dụng. Số dòng SQL Server quét nội bộ có thể cao hơn.
- KiB là mức tăng bộ đếm cấp phát .NET toàn tiến trình trong khoảng xử lý, có thể gồm tác vụ nền. Chưa đo đỉnh RAM.
- Thời gian tính từ sau khi mở kết nối đến khi middleware hoàn tất, gồm dựng HTML hoặc JSON. Không gồm tải tài nguyên và vẽ trên trình duyệt.
- p50 và p95 theo thứ hạng làm tròn lên. Với 12 mẫu, p95 chính là mẫu chậm nhất, dễ chịu ảnh hưởng của nhiễu.
- Khóa là p95 số micro giây SQL Server thực hiện lệnh lấy khóa ứng dụng, gồm cả chi phí gọi. Đây là ước lượng thời gian chờ, có thể bằng 0 do độ phân giải đồng hồ. Chưa tách riêng thời gian bị chặn khi nhiều xe đồng thời. Dấu gạch chỉ luồng không gọi khóa này.

## Số đo trước → sau

Một giá trị duy nhất biểu thị kết quả giống nhau. Các cột lệnh, dòng và KiB dùng trung vị.

| Bãi | Đường dẫn | Lệnh | Dòng | KiB | p50 ms | p95 ms | Khóa µs |
|---:|---|---:|---:|---:|---:|---:|---:|
| 3 | / | 4 | 342 | 467 → 465 | 7.84 → 8.02 | 9.38 → 9.17 | - |
| 3 | /Owner | 12 → 10 | 1438 → 358 | 1546 → 798 | 32.70 → 21.00 | 36.69 → 22.96 | - |
| 3 | /Home/GetIndoorMapState | 4 | 253 | 363 | 6.45 → 6.85 | 7.41 → 8.29 | - |
| 3 | /Owner/Infrastructure | 6 | 355 → 261 | 922 → 612 | 18.18 → 11.88 | 57.14 → 12.35 | - |
| 3 | /Owner/Billing | 16 → 15 | 56 → 55 | 929 → 921 | 34.89 → 32.94 | 41.69 → 42.25 | - |
| 3 | /Booking/Confirm | 11 | 26 | 333 → 334 | 15.44 → 15.83 | 21.62 → 21.99 | 1066 → 1035 |
| 3 | /api/gate/check-in | 11 | 27 | 322 | 13.34 → 13.88 | 14.69 → 54.99 | 1106 → 0 |
| 30 | / | 4 | 369 | 653 | 8.79 → 9.28 | 13.43 → 11.05 | - |
| 30 | /Owner | 12 → 10 | 11185 → 385 | 7260 → 1483 | 77.40 → 43.74 | 121.92 → 53.90 | - |
| 30 | /Home/GetIndoorMapState | 4 | 253 | 363 | 7.51 → 7.72 | 9.13 → 8.59 | - |
| 30 | /Owner/Infrastructure | 6 | 382 → 288 | 1220 → 805 | 23.94 → 13.99 | 46.60 → 21.84 | - |
| 30 | /Owner/Billing | 16 → 15 | 110 → 109 | 2581 → 2476 | 133.14 → 75.64 | 228.90 → 93.05 | - |
| 30 | /Booking/Confirm | 11 | 26 | 344 → 334 | 17.16 → 16.68 | 29.07 → 20.30 | 0 |
| 30 | /api/gate/check-in | 11 | 27 | 321 → 322 | 13.82 → 14.63 | 19.77 → 16.66 | 0 → 1011 |
| 100 | / | 4 | 439 | 1154 → 1151 | 9.55 → 13.55 | 16.30 → 14.52 | - |
| 100 | /Owner | 12 → 10 | 36455 → 455 | 25247 → 5707 | 170.75 → 100.09 | 231.41 → 132.33 | - |
| 100 | /Home/GetIndoorMapState | 4 | 253 | 363 | 7.91 → 8.77 | 9.28 → 10.06 | - |
| 100 | /Owner/Infrastructure | 6 | 452 → 358 | 2022 → 1318 | 19.34 → 19.06 | 35.76 → 22.33 | - |
| 100 | /Owner/Billing | 16 → 15 | 250 → 249 | 13617 → 12757 | 505.55 → 205.97 | 588.46 → 218.47 | - |
| 100 | /Booking/Confirm | 11 | 26 | 335 → 333 | 13.71 → 14.90 | 21.87 → 22.63 | 0 |
| 100 | /api/gate/check-in | 11 | 27 | 323 → 322 | 11.65 → 13.11 | 16.95 → 15.93 | 6686 → 0 |

## Kiểm tra tính đúng và lựa chọn

| Bãi | Lượt ban đầu | Giao dịch đã thu | Tổng thu trước và sau | Chỗ trống bãi 1 |
|---:|---:|---:|---:|---:|
| 3 | 904 | 901 | 9.050.000đ | 97 → 69 |
| 30 | 9.004 | 9.001 | 90.050.000đ | 97 → 69 |
| 100 | 30.004 | 30.001 | 300.050.000đ | 97 → 69 |

Cả hai phiên bản cho cùng số lượt từng ngày và cùng số dư sức chứa sau 14 lượt giữ, 14 xe vào. Đối chiếu số lượt 7 ngày với SQL ở cả hai bản. Bản sau bổ sung so sánh từng điểm doanh thu 7 ngày với SQL. Tổng thu không đổi trong từng lần chạy.

Giữ cách tổng hợp theo ngày trên SQL, dùng lại các lượt đang đỗ để đếm xe, chỉ lấy thiết bị và sơ đồ của bãi đang chọn. Đối soát gom chứng từ theo lượt trước khi nối, giữ cả lượt thiếu chứng từ. Phạm vi đối soát toàn lịch sử độc lập với bộ lọc ngày của bảng giao dịch.

Trang chủ ở 100 bãi tăng trung vị 4 ms. p95 nhận xe ở 3 bãi tăng từ 14,69 lên 54,99 ms nhưng ở 100 bãi giảm nhẹ. Các luồng này không đổi số lệnh và dòng đọc. Chưa đủ bằng chứng quy nguyên nhân hoặc chia khóa ghi. Cần chạy tải đồng thời, nhiều sơ đồ lớn, theo dõi khóa bị chặn và đo dài hơn trên máy triển khai trước khi quyết định.

## Chạy lại

Từ thư mục gốc trên Windows có .NET 10, dotnet-ef, Node, PowerShell 7, sqlcmd và SQL Express. Dùng máy thử có quyền tạo và dọn database. Để trống cổng 5177. Công cụ chỉ ghi số đo vào tệp tạm của lần chạy. Mỗi lần chạy tạo database có tên ngẫu nhiên, dừng tiến trình và dọn dữ liệu thử trong finally.

```powershell
dotnet build -c Release -p:MeasureParking=true
if ($LASTEXITCODE) { throw "Build failed" }
try {
    foreach ($size in 3,30,100) {
        pwsh -NoProfile -File tests/Performance/run.ps1 -Lots $size
        if ($LASTEXITCODE) { throw "Benchmark failed" }
    }
} finally {
    dotnet build -c Release --no-restore
}
```

Bản Release thông thường không biên dịch [bộ đo](../../tests/Performance/Probe.cs). [Kịch bản](../../tests/Performance/measure.cjs) kiểm tra tên database và cổng thông qua bộ kiểm thử tích hợp.
