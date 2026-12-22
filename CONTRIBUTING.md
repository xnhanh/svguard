# Đóng góp

Cảm ơn bạn muốn giúp. Phần cộng đồng đóng góp nhiều nhất là **luật phát hiện**.

## Quy tắc

- **Không nhận code chép từ mod không có giấy phép mở**, kể cả Stardew Anti-Cheat của Olwtelet, kể cả bản dịch hay viết lại. Chỉ nhận ý tưởng chung và code bạn tự viết.
- **Mỗi luật mới phải có test** trong `tests/StardewValleyGuard.Tests`, dựng bằng chuỗi trạng thái sẵn có (xem `LedgerTests.cs`), gồm cả ca bắt đúng và ca không bắt nhầm.
- Mỗi luật phải trả về **lý do bằng chữ** để host đọc được.
- Mã trong `StardewValleyGuard.Core` không được phụ thuộc game hay SMAPI.
- Muốn dùng thông tin từ DLL game: chỉ ghi tên hàm/trường bạn đã xác nhận bằng ILSpy trên máy mình. Không đưa DLL hay mã giải dịch của game vào repo.
- Đóng góp được phát hành theo GPL-3.0 kèm ngoại lệ liên kết với Stardew Valley và SMAPI ở cuối file `LICENSE`.

## Quy trình

1. Mở issue mô tả luật hoặc lỗi (có mẫu sẵn).
2. Fork, tạo nhánh, viết code và test, chạy `dotnet test`.
3. Mở pull request, ghi rõ ca dương tính giả bạn đã cân nhắc.
