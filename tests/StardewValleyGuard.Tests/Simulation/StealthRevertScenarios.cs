using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>
/// Hủy ngầm (tùy chọn, mặc định tắt): hủy đúng phần gian lận, không đụng phần hợp lệ, không hủy khi chưa đủ chắc,
/// và không để việc tự hủy trở thành nguồn hợp lệ cho lần gian lận sau.
/// </summary>
public class StealthRevertScenarios
{
    private static GuardOptions On(int cap = 6) => new()
    {
        EnableStealthRevert = true, RevertDelayMinSeconds = 20, RevertDelayMaxSeconds = 90, RevertMaxPerFarmerPerDay = cap,
    };

    /// <summary>Mọi loại hủy được bật: chỉ để kiểm tra bộ lập lịch cho tương lai có mod đồng hành (host một mình chỉ hủy được tiền).</summary>
    private static GuardOptions OnAll() { var o = On(); o.RevertKinds = new() { "Money", "Item", "QiGems", "SkillLevel" }; return o; }

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? On()) { Companion = (o ?? On()).RevertKinds.Count > 1 };   // nhiều loại hủy chỉ để thử bộ lập lịch cho mod đồng hành
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    /// <summary>Chờ qua hết khoảng trễ tối đa của việc hủy.</summary>
    private static void WaitForReverts(Sim s) => s.Seconds(150);

    // ---------- Mặc định tắt, và điều kiện để hủy ----------

    [Fact]
    public void MacDinhTat_CheatTienKhongBiHuy()
    {
        var (s, f) = Start(new GuardOptions());
        f.Money += 100_000; s.Settle(); WaitForReverts(s);
        Assert.Equal(100_500, f.Money);
        Assert.Empty(s.Reverts);
    }

    [Fact]
    public void BatTuyChon_CheatTienBiHuyDungPhanGianLan_SauKhoangTre()
    {
        var (s, f) = Start();
        f.Money += 100_000;
        long cheatTick = s.Tick;
        s.Seconds(15);
        Assert.Equal(100_500, f.Money);                                          // chưa tới hạn: trễ tối thiểu 20 giây
        WaitForReverts(s);
        Assert.Equal(500, f.Money);                                              // phần gian lận bị hủy, về đúng số cũ
        var (tick, _, applied) = Assert.Single(s.Reverts);
        double delaySec = (tick - cheatTick) / 60.0;
        Assert.InRange(delaySec, 20, 100);                                       // trong khoảng trễ cấu hình (cộng thời gian chờ nguồn)
        Assert.Equal(100_000, applied.Amount);
    }

    [Fact]
    public void HuyDungPhanGianLan_TienBanDoHopLeVanGiuNguyen()
    {
        var (s, f) = Start();
        f.Set("(O)24", "Parsnip", 40, 35, -75); s.Rebase(f);
        f.Remove("(O)24", 40); f.Money += 1400; s.Seconds(10);                   // bán đồ hợp lệ
        f.Money += 60_000; WaitForReverts(s);
        Assert.Equal(500 + 1400, f.Money);
        Assert.Equal(60_000, Assert.Single(s.Reverts).Applied.Amount);
    }

    [Fact]
    public void GianLanNho_DuoiMucDiemToiThieu_KhongBiHuy()
    {
        var (s, f) = Start();
        f.Money += 3000; s.Settle(); WaitForReverts(s);                          // 6 điểm: dưới 10
        Assert.Equal(3500, f.Money); Assert.Empty(s.Reverts);
    }

    [Fact]
    public void MucNguoiChoiChuaDen_High_KhongBiHuyDuPhatHienLonHonMuc()
    {
        var (s, f) = Start();
        f.Money += 12_000; s.Settle(); WaitForReverts(s);                        // 24 điểm: mức Trung bình, chưa tới Cao
        Assert.Equal(12_500, f.Money); Assert.Empty(s.Reverts);
    }

    // ---------- Từng loại ----------

    [Fact]
    public void HuyDo_999ThoiIridium_GiuLaiDoHopLe()
    {
        var (s, f) = Start(OnAll()); f.Place("FarmHouse", LocationKind.Indoors);
        f.Set("(O)24", "Parsnip", 12, 35, -75); s.Rebase(f);
        f.Add("(O)337", "Iridium Bar", 999, 1500, -15); WaitForReverts(s);
        Assert.Equal(0, f.Count("(O)337"));
        Assert.Equal(12, f.Count("(O)24"));                                      // đồ hợp lệ không bị đụng
    }

    [Fact]
    public void HuyDaQuyQi_GiuLaiPhanNhanHopLeTuDonQi()
    {
        var (s, f) = Start(OnAll());
        s.QiClaim(f, 25); f.QiGems += 25; s.Seconds(3);
        f.QiGems += 120; WaitForReverts(s);
        Assert.Equal(25, f.QiGems);
        Assert.Equal(120, Assert.Single(s.Reverts).Applied.Amount);
    }

    [Fact]
    public void HuyCapKyNang_VeDungCapKinhNghiemChoPhep()
    {
        var (s, f) = Start(OnAll());
        f.Xp[0] = 380; f.Levels[0] = 2; s.Rebase(f);
        f.Levels[0] = 10; WaitForReverts(s);
        Assert.Equal(2, f.Levels[0]);                                            // về cấp 2, đúng với 380 kinh nghiệm
        Assert.Equal(380, f.Xp[0]);
    }


    // ---------- Quyền ghi đè của host (đã đọc mã game): chỉ tiền hủy được ----------

    [Fact]
    public void MacDinh_HostChiHuyDuocTien_DoDaQuyVaKyNangKhongBiHuyTuHost()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors);
        f.Add("(O)337", "Iridium Bar", 500, 1500, -15); f.QiGems += 100; f.Levels[0] = 10; f.Money += 60_000;
        WaitForReverts(s);
        Assert.Equal(500, f.Count("(O)337")); Assert.Equal(100, f.QiGems); Assert.Equal(10, f.Levels[0]);   // không đụng tới (host không ghi được)
        Assert.Equal(500, f.Money);                                                                        // tiền thì hủy được
        Assert.All(s.Reverts, r => Assert.Equal(RevertKind.Money, r.Applied.Kind));
        Assert.True(s.Peak(f) >= ScoreLevel.VeryHigh);                                                     // vẫn bị tính điểm và báo như cũ
    }


    // ---------- Tái hiện lỗi thử trong game: cheat nhiều lần liên tiếp ----------

    [Fact]
    public void CheatTienNhieuLanLienTiep_MoiLanDeuBiHuy()
    {
        var (s, f) = Start();
        for (int i = 0; i < 4; i++)
        {
            f.Money += 1_000_000;
            WaitForReverts(s);
            Assert.Equal(500, f.Money);                                          // lần nào cũng về đúng số cũ
        }
        Assert.Equal(4, s.Reverts.Count);
        Assert.All(s.Reverts, r => Assert.Equal(1_000_000, r.Applied.Amount));
    }

    [Fact]
    public void CheatDonDapNhieuKhoan_GopThanhMotLanHuy_KhongRaiRacTungKhoan()
    {
        var (s, f) = Start();
        long first = s.Tick;
        f.Money += 1_000_000; s.Seconds(2);
        f.Money += 100_000; s.Seconds(2);
        f.Money += 10_000; s.Seconds(2);
        f.Money += 1_000_000;
        WaitForReverts(s);
        Assert.Equal(500, f.Money);
        var (tick, _, applied) = Assert.Single(s.Reverts);                       // một lần hủy gộp thay vì bốn lần rải rác
        Assert.Equal(2_110_000, applied.Amount);
        Assert.InRange((tick - first) / 60.0, 10, 100);                          // trong khoảng trễ tính từ khoản đầu tiên
    }

    [Fact]
    public void GopViecHuy_KhongTonThemHanMucMoiNgay()
    {
        var (s, f) = Start(On(cap: 1));
        f.Money += 100_000; s.Seconds(2); f.Money += 100_000; s.Seconds(2); f.Money += 100_000;
        WaitForReverts(s);
        Assert.Equal(500, f.Money);                                              // dù hạn mức chỉ 1 lần, ba khoản đến gần nhau vẫn gộp và hủy hết
        Assert.Single(s.Reverts);
    }

    [Fact]
    public void KhoanNhoDuocGomVaHuyCungKhiNguoiChoiToiMuc()
    {
        var (s, f) = Start();
        for (int i = 0; i < 5; i++) { f.Money += 300; s.Seconds(1); }            // 0,6 điểm mỗi lần: chưa tới mức nên chỉ gom lại
        s.Seconds(120);
        Assert.Empty(s.Reverts); Assert.Equal(500 + 1500, f.Money);              // chưa hủy gì khi người đó chưa tới mức Cao
        f.Money += 100_000; WaitForReverts(s);                                   // tới mức Cao: hủy gộp cả khoản lớn lẫn các khoản nhỏ đã gom
        Assert.Equal(500, f.Money);
        Assert.Equal(101_500, Assert.Single(s.Reverts).Applied.Amount);
    }

    [Fact]
    public void TheoDoiViecDangCho_ThayGioDuKienVaCoTheHuyNganh()
    {
        var (s, f) = Start();
        f.Money += 500_000; s.Seconds(4);
        var pending = Assert.Single(s.Engine.PendingRevertList);
        Assert.InRange((pending.DueTick - s.Tick) / 60.0, -5, 90);               // còn chờ tối đa 90 giây
        var all = s.Engine.TakeAllReverts();                                     // lệnh "svguard revert now"
        Assert.Single(all); Assert.Equal(0, s.Engine.PendingReverts);
    }

    [Fact]
    public void TreBang0_HuyNgayOLanChupKeTiep()
    {
        var o = On(); o.RevertDelayMinSeconds = 0; o.RevertDelayMaxSeconds = 0;
        var (s, f) = Start(o);
        f.Money += 500_000; s.Seconds(6);
        Assert.Equal(500, f.Money);                                              // grace chờ nguồn 2 giây rồi hủy ngay, không chờ thêm
        Assert.Single(s.Reverts);
    }


    // ---------- Ví chung: không bao giờ trừ tiền (cả đội cùng mất) ----------

    [Fact]
    public void ViChung_CheatDoVaKyNangVanBiBat_KhongAiBiTruTien()
    {
        var s = new Sim(On());
        var cheat = s.Join(3, "nhi"); var good = s.Join(4, "huy");
        cheat.SeparateWallet = false; good.SeparateWallet = false; s.Rebase(cheat); s.Rebase(good); s.Seconds(5);
        cheat.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        cheat.Add("(O)337", "Iridium Bar", 999, 1500, -15); cheat.Money += 500_000; cheat.Levels[0] = 10;
        s.Settle(); WaitForReverts(s);
        Assert.NotEmpty(s.For(cheat, "tao-do"));                                 // vẫn bị bắt và tính điểm
        Assert.NotEmpty(s.For(cheat, "ky-nang"));
        Assert.Empty(s.For(cheat, "tao-tien"));                                  // luật tiền tắt ở ví chung: không biết ai làm tiền tăng
        Assert.Empty(s.Reverts);                                                 // không hủy gì
        Assert.Equal(500_500, cheat.Money); Assert.Equal(500, good.Money);       // tiền không bị trừ, người khác không bị đụng
        Assert.Equal(ScoreLevel.None, s.Level(good));
    }

    [Fact]
    public void ChuyenSangViChungTruocGioHuy_BoQuaVoiLyDoRoRang()
    {
        var s = new Sim(On());
        var cheat = s.Join(3, "nhi"); var good = s.Join(4, "huy"); s.Seconds(5);
        cheat.Money += 200_000; s.Seconds(8);                                    // ví riêng: phát hiện và lên lịch hủy
        Assert.Equal(1, s.Engine.PendingReverts);
        cheat.SeparateWallet = false; good.SeparateWallet = false;               // host đổi sang ví chung trước giờ hủy
        WaitForReverts(s);
        Assert.Empty(s.Reverts);
        var skip = Assert.Single(s.Skipped);
        Assert.Contains("ví chung", skip.Reason);                                // ghi rõ lý do bỏ qua
        Assert.Equal(200_500, cheat.Money); Assert.Equal(500, good.Money);
    }

    [Fact]
    public void ViChung_PhatHienTienKhongBaoGioDuocLenLich()
    {
        var s = new Sim(On());
        var f = s.Join(3, "nhi"); f.SeparateWallet = false; s.Rebase(f); s.Seconds(5);
        f.Money += 1_000_000; s.Settle(); WaitForReverts(s);
        Assert.Equal(0, s.Engine.PendingReverts); Assert.Empty(s.Reverts);
        Assert.Equal(1_000_500, f.Money);
    }

    [Fact]
    public void ViRieng_VanHuyBinhThuong_KhongBiAnhHuongBoiMucViChung()
    {
        var s = new Sim(On());
        var cheat = s.Join(3, "nhi"); var good = s.Join(4, "huy"); s.Seconds(5);
        cheat.Money += 200_000; WaitForReverts(s);
        Assert.Equal(500, cheat.Money); Assert.Equal(500, good.Money);
        Assert.Empty(s.Skipped);
    }

    // ---------- An toàn ----------

    [Fact]
    public void TuHuy_KhongThanhNguonHopLeChoLanGianLanSau()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors);
        f.Money += 100_000;
        while (s.Reverts.Count == 0) s.Frames(1);                                // tới khi host vừa hủy tiền
        s.Frames(1);
        f.Add("(O)337", "Iridium Bar", 20, 1000, -15); s.Settle();               // ngay sau đó cheat đồ, trị giá không vượt tiền vừa mất
        Assert.NotEmpty(s.For(f, "tao-do"));                                     // vẫn bị bắt: tiền bị hủy không phải "tiền tiêu"
    }

    [Fact]
    public void MayNguoiChoiGhiDe_HuyKhongCoTacDung_NgungHuyVoIch()
    {
        var (s, f) = Start(); s.FarmhandOverwrites = true;
        f.Money += 100_000; WaitForReverts(s);
        Assert.Contains(f.Id, s.RevertIneffective);                              // nhận ra hủy không có tác dụng
        int attempts = s.Reverts.Count;
        f.Money += 100_000; WaitForReverts(s);
        Assert.Equal(attempts, s.Reverts.Count);                                 // không hủy thêm với người này
    }

    [Fact]
    public void TranHuyMoiNguoiMoiNgay()
    {
        var (s, f) = Start(On(cap: 2));
        for (int i = 0; i < 4; i++) { f.Money += 60_000; WaitForReverts(s); }
        Assert.Equal(2, s.Reverts.Count);                                        // hết hạn mức hủy trong ngày
        s.NextDay(); f.Money += 60_000; WaitForReverts(s);
        Assert.Equal(3, s.Reverts.Count);                                        // sang ngày mới được hủy tiếp
    }

    [Fact]
    public void NguoiChoiRoiMangTruocKhiToiHan_ViecHuyGiuLai_HuyKhiHoVaoLai()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(8);
        s.Leave(f); WaitForReverts(s);
        Assert.Empty(s.Reverts);                                                 // đang offline: chưa hủy được
        Assert.Equal(1, s.Engine.PendingReverts);                                // nhưng việc hủy không mất
        s.Farmers[f.Id] = f; s.Frames(1); WaitForReverts(s);                     // người này vào lại (tiền vẫn còn trong save)
        Assert.Equal(500, f.Money);
        Assert.Single(s.Reverts);
    }

    [Fact]
    public void HangChoGhiRaFile_MoLaiGame_VanHuyTiep()
    {
        var (s, f) = Start();
        f.Money += 200_000; s.Seconds(8);                                        // đã phát hiện, việc hủy đang chờ
        var saved = s.Engine.ExportPending(s.Tick);                              // ghi ra file khi tắt game
        Assert.Single(saved);
        var s2 = new Sim(On());                                                  // mở lại game: bộ đếm tick về 0, engine mới
        var f2 = s2.Join(3, "nhi"); s2.Seconds(3);
        f2.Money = 200_500; s2.Rebase(f2);                                       // tiền cheat vẫn còn trong save
        s2.Engine.ImportPending(saved, s2.Tick);
        WaitForReverts(s2);
        Assert.Equal(500, f2.Money);
        Assert.Equal(200_000, Assert.Single(s2.Reverts).Applied.Amount);
    }

    [Fact]
    public void NhapHangCho_ThoiGianConLaiDuocGiu_KhongHuyNgayLapTuc()
    {
        var o = On(); o.RevertDelayMinSeconds = 60; o.RevertDelayMaxSeconds = 60;
        var (s, f) = Start(o);
        f.Money += 200_000; s.Seconds(8);
        var saved = s.Engine.ExportPending(s.Tick);
        Assert.InRange(saved[0].RemainingTicks / 60.0, 40, 60);
        var e2 = new GuardEngine(o, new System.Random(1));
        e2.ImportPending(saved, 1000);
        Assert.Empty(e2.TakeDueReverts(1000 + 30 * 60));                         // 30 giây sau: chưa tới
        Assert.Single(e2.TakeDueReverts(1000 + 61 * 60));                        // 61 giây sau: tới hạn
    }

    [Fact]
    public void ChiHuyDungNguoiGianLan_NguoiChoiBinhThuongKhongBiDung()
    {
        var s = new Sim(On());
        var cheat = s.Join(3, "nhi"); var good = s.Join(4, "huy"); s.Seconds(5);
        cheat.Money += 90_000; good.Money += 0;
        good.Set("(O)24", "Parsnip", 20, 35, -75); s.Rebase(good);
        good.Remove("(O)24", 20); good.Money += 700; WaitForReverts(s);
        Assert.Equal(500, cheat.Money); Assert.Equal(1200, good.Money);
        Assert.All(s.Reverts, r => Assert.Equal(cheat.Id, r.FarmerId));
    }

    [Fact]
    public void KhongBaoGioHuy_OcChoVang_DichChuyen_TocDo()
    {
        var (s, f) = Start();
        s.WalnutFound += 40; s.WalnutBalance += 40;                              // team-level, không biết ai
        for (int i = 0; i < 6; i++) { f.X += 3000; s.Seconds(3); }               // dịch chuyển
        s.Walk(f, 20, 30);                                                       // chạy nhanh
        WaitForReverts(s);
        Assert.Empty(s.Reverts);
    }

    [Fact]
    public void BatTuyChon_NhungChoiBinhThuong_KhongHuyGiVaKhongDoiTrangThai()
    {
        var (s, f) = Start();
        f.Place("Blacksmith", LocationKind.Indoors);
        f.Set("(O)535", "Geode", 6, 50, 0, geode: true); f.Set("(O)24", "Parsnip", 30, 35, -75); s.Rebase(f);
        for (int i = 0; i < 6; i++) { f.Remove("(O)535", 1); s.Seconds(1); f.Add("(O)538", "Alamite", 1, 150, -12); s.Seconds(2); }
        f.Remove("(O)24", 30); f.Money += 1050; s.QiClaim(f, 20); f.QiGems += 20; s.OrderMoney(f, 4000); f.Money += 4000;
        f.Place("Shed", LocationKind.Indoors); s.Loc("Shed").Machines["(O)72"] = 4; s.Seconds(5);
        s.Loc("Shed").Machines.Clear(); f.Add("(O)72", "Diamond", 4, 750, -2); s.Walk(f, 5.5, 30); s.Settle(); WaitForReverts(s);
        Assert.Empty(s.Reverts); Assert.Empty(s.For(f));
        Assert.Equal(500 + 1050 + 4000, f.Money); Assert.Equal(20, f.QiGems); Assert.Equal(4, f.Count("(O)72")); Assert.Equal(6, f.Count("(O)538"));
    }

    [Fact]
    public void MayGhiDeTienNho_LapVoHan_NgungSauMotSoLan()
    {
        var o = On(); o.RevertMinPoints = 1000;                                  // mọi khoản đều "nhỏ" như ca thực tế (500g, dưới 1 điểm)
        var (s, f) = Start(o); s.FarmhandOverwrites = true;
        for (int i = 0; i < 40; i++) f.Money += 500;                             // đủ điểm lên mức High
        s.Seconds(5);
        for (int i = 0; i < 30; i++) { f.Money += 500; s.Seconds(12); }          // máy ghi đè tiền mỗi lần bị hủy
        Assert.True(s.RevertIneffective.Contains(f.Id), $"hủy={s.Reverts.Count} điểm={s.Score(f):0.#} mức={s.Level(f)} tiền={f.Money}");
        Assert.True(s.Engine.IsRevertBlocked(f.Id, RevertKind.Money));
        Assert.True(s.Reverts.Count <= 12, $"hủy {s.Reverts.Count} lần");
    }

    [Fact]
    public void BiChanHuyTien_SangNgayMoiThiThuLai()
    {
        var (s, f) = Start(); s.FarmhandOverwrites = true;
        f.Money += 100_000; WaitForReverts(s);
        Assert.True(s.Engine.IsRevertBlocked(f.Id, RevertKind.Money));
        s.NextDay(); s.Frames(2);
        Assert.False(s.Engine.IsRevertBlocked(f.Id, RevertKind.Money));
        s.Engine.ClearRevertBlock(f.Id);                                         // gỡ chặn thủ công
    }

    [Fact]
    public void BiChanHuyTien_KhongThuNoTuViNua()
    {
        var o = On(); o.EnableMovementFine = true; o.FineTakeFromWallet = true; o.FineGoldMovement = 50; o.MovementFineMinLevel = ScoreLevel.None;
        var (s, f) = Start(o); s.FarmhandOverwrites = true;
        f.Money += 100_000; WaitForReverts(s);
        Assert.True(s.Engine.IsRevertBlocked(f.Id, RevertKind.Money));
        f.Money = 2000;
        f.BuffSpeed = 10; s.Seconds(5);                                          // buff tốc độ bị phạt 50g: ghi nợ nhưng không thu thẳng từ ví
        Assert.Equal(2000, f.Money);
    }
}
