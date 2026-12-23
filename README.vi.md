# Stardew Valley Guard

*[English](README.md) · Tiếng Việt*

> [!WARNING]
> **Hãy sao lưu file save trước.** Khi bạn bật một phản ứng, mod sẽ thay đổi save chung. Nó có thể lấy lại tiền, lấy đồ khỏi rương, đặt lại hoặc làm héo cây, và với các tùy chọn thử nghiệm còn có thể làm máy chạy chậm, cây không lớn, vật nuôi kém vui hoặc thu nợ. Việc phát hiện có thể sai, nhất là khi có mod khác thay đổi tiền, đồ hay tốc độ, nên người chơi trung thực có thể mất tiến trình.
>
> Hãy để chế độ chỉ báo cáo (mặc định) vài buổi và xem log trước khi bật phản ứng. Các tính năng thử nghiệm dễ báo nhầm người trung thực hơn.
>
> Nếu mod làm nhầm, mở tab Nhật ký và bấm Hoàn tác, hoặc chạy `svguard undo` trong console SMAPI. Một số thứ không khôi phục được, ví dụ cây đã thu hoạch.

Mod SMAPI cho Stardew Valley 1.6 chơi nhiều người. Mod chạy trên máy host, nhận ra khi farmhand dùng cheat (CJB Cheats Menu và các công cụ tương tự), cho host biết vì sao, và có thể (nếu bạn bật) gỡ lại một phần những gì cheat làm với nông trại chung.

Chỉ máy host cần cài. Mod bắt đầu ở chế độ chỉ báo cáo: mọi phản ứng đều tắt cho tới khi bạn bật, và mod không bao giờ tự kick ai.

Mã nguồn và bản phát hành: <https://github.com/xnhanh/svguard> · Nexus Mods: <https://www.nexusmods.com/stardewvalley/mods/57524>

> **Tình trạng:** đây là dự án mình làm vào thời gian rảnh, nên cập nhật khi có dịp. Bạn cứ thoải mái báo lỗi hay gửi đóng góp, mình đều đọc hết, chỉ là đôi khi trả lời hơi chậm.

Trong bài này, host là người mở nông trại, farmhand là người vào chơi cùng.

Menu, nhật ký và thông báo có tiếng Việt và tiếng Anh: chọn ở tab Cơ bản, mục Ngôn ngữ / Language (Tự động, English hoặc Tiếng Việt). Tự động chọn tiếng Việt nếu Windows hoặc game dùng tiếng Việt, ngoài ra là tiếng Anh. Một số phần vẫn chỉ có tiếng Việt: kết quả `svguard doctor` và `svguard report`, file log chi tiết, chú thích trong mã và mã luật.

<!-- Ảnh chụp cần thêm: images/menu.png (menu ~, tab Luật) và images/log.png (tab Nhật ký). Sau đó chèn vào đây bằng ![Menu cài đặt](images/menu.png) -->

## Cài đặt

Cần Stardew Valley 1.6 và [SMAPI](https://smapi.io) 4.x.

1. Tải mod ở [trang phát hành](https://github.com/xnhanh/svguard/releases) rồi giải nén. Nếu chưa có bản phát hành, xem mục [Tự build từ mã nguồn](#tự-build-từ-mã-nguồn).
2. Chép thư mục mod vào thư mục `Mods` của game.
3. Mở game bằng SMAPI và mở nông trại nhiều người như bình thường.

Nên chơi ví riêng. Với ví chung mod không biết tiền nào của ai, nên các luật tiền theo từng người tự tắt và mod chỉ cảnh báo khi tiền chung tăng mà không rõ lý do.

## Cách dùng

Mod kiểm tra từng farmhand mỗi nửa giây và tính điểm nghi ngờ. Mỗi sự kiện đáng ngờ cộng điểm, điểm giảm dần theo thời gian (khoảng 10 phút giảm một nửa). Khi ai đó lên mức "trung bình", màn hình host hiện thông báo.

| Mức | Từ |
| --- | --- |
| thấp | 5 điểm |
| trung bình | 15 điểm |
| cao | 40 điểm |
| rất cao | 100 điểm |

Điểm chỉ là gợi ý, không phải bằng chứng. Hãy xem lý do trước khi nghi ngờ ai.

- Bấm phím `` ` `` hoặc `~` để mở menu cài đặt. Menu không cần mod nào khác; Generic Mod Config Menu cũng dùng được nếu bạn có.
- Bấm F8 để mở bảng điểm.
- Gõ `svguard explain <tên>` trong console SMAPI để xem vì sao ai đó bị cộng điểm.

Các tab của menu:

| Tab | Nội dung |
| --- | --- |
| Cơ bản | Cách và lúc nào mod báo cho bạn |
| Luật | Mod theo dõi những gì |
| Phản ứng | Mod được phép làm gì |
| Nâng cao | Chỉnh chi tiết |
| Nhật ký | Chuyện đã xảy ra, có nút Hoàn tác |

Bấm vào một con số để gõ giá trị, rồi bấm Lưu.

## Mod làm được gì và không làm được gì

Game tin máy của từng người chơi về tiền, túi đồ, kỹ năng và vị trí. Host nhìn thấy những thứ đó nhưng không sửa chắc chắn được, vì game của người chơi chỉ cần ghi lại giá trị cũ. Cây, rương, máy và vật nuôi nằm ở phía host nên mod làm được nhiều hơn ở đó.

| Cheat | Mod nhận ra? | Gỡ lại được nếu bạn cho phép? |
| --- | --- | --- |
| Tiền từ hư không | có | thường được, với ví riêng |
| Đồ từ hư không | có | chỉ khi họ cất vào rương trên bản đồ của host |
| Cây lớn giữa ngày | có | có, cây bị đặt lại hoặc làm héo |
| Đá quý Qi từ hư không | có | không, chỉ ghi log |
| Chạy nhanh, dịch chuyển, đi xuyên tường | có | không, chỉ ghi log |
| Năng lượng vô hạn | có | không, chỉ ghi log |
| Thân thiết NPC tăng vọt | có | không, chỉ ghi log |
| Cấp kỹ năng không khớp kinh nghiệm | có | không, chỉ ghi log |
| Óc chó vàng thừa | cảnh báo, không biết ai làm | không |
| Máu vô hạn | không, game không gửi máu lên host | không |

Cheat chia nhỏ thành nhiều lần vẫn bị cộng dồn. Với cây, mod chỉ nêu tên ai đó khi họ ở đó một mình.

Mod cũng không bắt được host gian lận (host giữ thế giới nên được tin), không chặn trước được, và không phải lúc nào cũng đúng: có thể bỏ sót cheat hoặc báo nhầm người chơi thật, nhất là khi mod khác thay đổi tiền, đồ hay tốc độ. Danh sách mod lấy từ máy người chơi nên giả được.

Mod đọc danh sách mod SMAPI của từng người và báo nếu thấy mod cheat. Tractor Mod và Stardew Valley Expanded có sẵn trong danh sách mod được phép, nên các luật liên quan được bỏ qua với người dùng chúng. Thêm mod khác bằng `svguard allow`.

Các luật mặc định tắt: túi đồ to ra không qua Pierre, nâng nhà không qua Robin, công trình xây nhanh, đất tự tưới, nâng công cụ tức thì, nghề không khớp cấp kỹ năng, và Iridium tăng vọt.

## Phản ứng

Tất cả mặc định tắt, nằm ở tab Phản ứng. Nên chơi vài buổi ở chế độ chỉ báo cáo trước.

| Muốn | Bật | Kết quả |
| --- | --- | --- |
| Lấy lại tiền cheat | Bật hủy ngầm | Sau một khoảng trễ ngẫu nhiên, host trừ lại đúng phần tiền cheat |
| Lấy đồ cheat khỏi rương | Bật hủy ngầm (và Lấy lại đồ cheat khỏi rương, bật sẵn) | Đồ bị báo mà người đó vừa cất vào rương bị lấy lại |
| Gỡ cây lớn do cheat | Bật hủy ngầm và Hủy cả cây lớn giữa ngày | Cây lùi một giai đoạn hoặc héo, tùy mục Cách hủy cây |
| Làm máy của người cheat chạy chậm | Máy chạy chậm hơn | Chỉ máy họ đặt |
| Cây của người cheat không lớn vài đêm | Cây không lớn một số đêm | Chỉ cây họ trồng |
| Vật nuôi của người cheat kém hơn | Vật nuôi kém hơn | Chỉ vật nuôi của họ |

- Mặc định phản ứng chỉ chạy khi điểm của người đó ở mức cao. Bạn chỉnh mức này ở tab Phản ứng.
- Lấy lại tiền có tác dụng với cheat cộng tiền. Nếu cheat khóa tiền ở một số cố định, mod tự ngừng và ghi vào log.
- Nếu tiền cheat đã bị tiêu, phần còn lại thành nợ cộng 10%. Nợ được thu từ ví người đó phần vượt 300g (công tắc Thu nợ thẳng từ ví, bật sẵn) và từ một nửa số tiền họ kiếm sau này. Chỉ chạy khi phản ứng tiền hoặc phạt tiền đang bật. Phần này còn thử nghiệm; tắt bằng Trừ dần nợ.
- Thử nghiệm, mặc định tắt: nhận ra máy xong quá nhanh, tình cảm vật nuôi tăng vọt, vận may đổi giữa ngày; tự sửa các máy và vật nuôi đó; phạt tiền.

Nếu mod làm nhầm, mở tab Nhật ký, chọn dòng đó và bấm Hoàn tác, rồi bấm lần nữa để xác nhận. Một số thứ không khôi phục được, ví dụ cây đã thu hoạch.

## Lệnh console

Gõ trong console SMAPI trên máy host. `svguard help` liệt kê đầy đủ.

| Lệnh | Việc |
| --- | --- |
| `svguard status` | Điểm nghi ngờ của mọi người |
| `svguard explain <tên>` | Vì sao người chơi bị cộng điểm |
| `svguard reset <tên>` | Xóa điểm khi báo nhầm |
| `svguard kick <tên>` | Kick người chơi (chỉ làm thủ công) |
| `svguard log [số dòng]` | In các sự kiện gần nhất |
| `svguard undo [số]` | Liệt kê việc hoàn tác được, hoặc hoàn tác một việc |
| `svguard mods [tên]` | Xem mod SMAPI của người chơi |
| `svguard allow` | Quản lý mod được phép, ví dụ `svguard allow add <ModId> <nhóm>` |
| `svguard menu open` | Mở menu cài đặt |
| `svguard board` | Mở bảng điểm |
| `svguard doctor` | Kiểm tra mod có chạy đúng không |
| `svguard report` | Tạo file zip để báo lỗi |

## Đã thử những gì

Đã thử trong game thật, với một host và một farmhand dùng CJB Cheats Menu: cheat tiền và lặng lẽ lấy lại tiền, tốc độ di chuyển, năng lượng vô hạn, thân thiết NPC, cây lớn giữa ngày và làm héo, kick, thùng giao hàng, `svguard doctor`, và nhật ký còn nguyên sau khi mở lại game.

Mới chỉ qua test tự động: mọi thứ còn lại. Gồm bảy luật mặc định tắt ở trên, các tính năng thử nghiệm về máy và vật nuôi, hình phạt lên máy, cây và vật nuôi của người cheat, lấy đồ lại từ rương, và danh sách mod được phép.

Muốn thử các luật đang tắt, bật trong tab Luật, hoặc đặt `true` trong khối `Detection` của `config.json`: `EnableBackpackRule`, `EnableHouseUpgradeRule`, `EnableFastBuildRule`, `EnableAutoWaterRule`, `EnableToolUpgradeRule`, `EnableProfessionRule`, `EnableIridiumRule`. Hãy tự thử trước khi tin kết quả.

## Cấu hình

`config.json` được tạo lần đầu bạn chạy mod. Dùng menu trong game để chỉnh sẽ dễ hơn. Log chi tiết nằm ở `Mods/<thư mục mod>/logs/`, tên dạng `guard-YYYYMMDD.log`.

## Báo lỗi

1. Trên máy host, chạy `svguard report` trong console SMAPI. Lệnh tạo `svguard-report-YYYYMMDD-HHMM.zip` trong thư mục mod.
2. Tải `SMAPI-latest.txt` lên [smapi.io/log](https://smapi.io/log) và copy link.
3. [Mở issue](https://github.com/xnhanh/svguard/issues) kèm file zip, link và chuyện đã xảy ra.

File zip không có file save. Đường dẫn thư mục, tên máy và email được che. Tên nhân vật, ID người chơi và danh sách mod được giữ vì giúp tìm lỗi. Trong zip có kết quả `svguard doctor`, bản tóm tắt (phiên bản, host hay farmhand, loại ví, người đang online, mod đã cài, lỗi đã bắt), `config.json`, `event-feed.json`, `pending-reverts.json` và 3 file log gần nhất. Bạn có thể mở ra xem trước khi gửi.

## Tự build từ mã nguồn

Cần .NET 6 SDK, Stardew Valley và SMAPI.

```powershell
dotnet test tests/StardewValleyGuard.Tests
dotnet build src/StardewValleyGuard.Mod -p:GamePath="<thư mục cài Stardew Valley>"
```

Build tự chép mod vào thư mục `Mods` của game. `StardewValleyGuard.Core` là C# thuần, không cần game, nên test chạy được mà không cần game.

Chú thích trong mã, tên test và mã luật (như `tui-do`, `nang-nha`) bằng tiếng Việt; tên lớp và hàm bằng tiếng Anh.

## Nguồn cảm hứng

Ý tưởng so sánh trạng thái mà host thấy, chấm điểm nghi ngờ và kiểm tra danh sách mod SMAPI được lấy cảm hứng từ mod [Stardew Anti-Cheat](https://www.nexusmods.com/stardewvalley/mods/51372) của Olwtelet trên Nexus. Cảm ơn tác giả. Code của dự án này được viết độc lập, không dựa trên code của mod đó.

## Ủng hộ

Mod miễn phí và sẽ luôn miễn phí. Nếu mod đã cứu nông trại của bạn và bạn muốn góp chút, có [Ko-fi](https://ko-fi.com/xnhanh). Hoàn toàn tùy ý; báo lỗi và góp ý cũng hữu ích không kém.

## Giấy phép

Copyright (C) 2026 Nhanh. Phần mềm được cấp phép theo [GPL-3.0](LICENSE), kèm một ngoại lệ theo mục 7 của GPL-3.0: được phép liên kết, nạp cùng tiến trình và chạy cùng Stardew Valley và SMAPI (phần mềm đóng mã hoặc có giấy phép khác) mà không vi phạm GPL. Toàn bộ code của dự án vẫn theo GPL-3.0; ngoại lệ không cấp thêm quyền gì với game hay SMAPI. Bản gốc tiếng Anh ở cuối file [LICENSE](LICENSE) là bản có hiệu lực.

Stardew Valley và SMAPI là sản phẩm của chủ sở hữu riêng; dự án này không phân phối lại mã hay tài nguyên của game.
