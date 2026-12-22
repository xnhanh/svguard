using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Kịch bản cheat từ đầu tới cuối: phải bị bắt, đúng luật, đúng người, đúng mức.</summary>
public class CheatScenarios
{
    private static (Sim sim, SimFarmer nhi) Start(GuardOptions? o = null)
    {
        var sim = new Sim(o);
        var nhi = sim.Join(3, "nhi");
        sim.Seconds(5); // chơi yên một lúc trước khi cheat
        return (sim, nhi);
    }

    private static void AssertCaught(Sim sim, SimFarmer f, string rule, ScoreLevel atLeast)
    {
        Assert.NotEmpty(sim.For(f, rule));
        Assert.True(sim.Peak(f) >= atLeast, $"{f.Name}: mức cao nhất đã báo {sim.Peak(f)}, điểm hiện tại {sim.Score(f):0.0}, cần ít nhất {atLeast}");
    }

    // ---------- Tiền và đồ ----------

    [Fact]
    public void CjbTaoTien100Nghin_MucRatCao()
    {
        var (s, f) = Start(); f.Money += 100_000; s.Settle();
        AssertCaught(s, f, "tao-tien", ScoreLevel.VeryHigh);
    }

    [Fact]
    public void CjbTaoTienChiaNho_100LanMoiLan1000g_VanLenCao()
    {
        var (s, f) = Start();
        for (int i = 0; i < 100; i++) { f.Money += 1000; s.Frames(1); }
        s.Settle();
        AssertCaught(s, f, "tao-tien", ScoreLevel.High);
    }

    [Fact]
    public void CjbThem999ThoiIridium_TrongNha_MucRatCao()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors);
        s.Frames(1);
        f.Add("(O)337", "Iridium Bar", 999, 1500, -15); s.Settle();
        AssertCaught(s, f, "tao-do", ScoreLevel.VeryHigh);
    }

    [Fact]
    public void CjbThemManhNguSac_DoHiemHeSoRieng_BiBat()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); s.Settle();
        AssertCaught(s, f, "tao-do", ScoreLevel.Low);
        Assert.Equal(12.0, s.For(f, "tao-do").Sum(x => x.Points), 1);
    }

    [Fact]
    public void CjbThem5KimCuongTrongNha_TinhDuNamVien()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        f.Add("(O)72", "Diamond", 5, 750, -2); s.Settle();
        AssertCaught(s, f, "tao-do", ScoreLevel.Low);
        Assert.Equal(7.5, s.For(f, "tao-do").Sum(x => x.Points), 1);
        Assert.Contains("+5", s.For(f, "tao-do")[0].Summary);
    }

    [Fact]
    public void CjbThem200ThoiVangTungCai_VanLenCao()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        for (int i = 0; i < 200; i++) { f.Add("(O)336", "Gold Bar", 1, 250, -15); s.Frames(1); }
        s.Settle();
        AssertCaught(s, f, "tao-do", ScoreLevel.High);
    }

    // ---------- Đá quý của Qi ----------

    [Fact]
    public void CjbThem100DaQuyQiOTrangTrai_MucCao()
    {
        var (s, f) = Start(); f.QiGems += 100; s.Settle();
        AssertCaught(s, f, "tao-da-quy-qi", ScoreLevel.High);
        Assert.Equal(50.0, s.For(f, "tao-da-quy-qi").Sum(x => x.Points), 1);
    }

    [Fact]
    public void CjbThem10DaQuyQi_NgoaiMo_TinhDu10()
    {
        var (s, f) = Start(); f.QiGems += 10; s.Settle();
        AssertCaught(s, f, "tao-da-quy-qi", ScoreLevel.Low);
        Assert.Equal(5.0, s.For(f, "tao-da-quy-qi").Sum(x => x.Points), 1);
    }

    [Fact]
    public void CjbThem10DaQuyQi_TrongMo_HanMucNhatLeTru3Vien_Con7()
    {
        var (s, f) = Start(); f.Place("UndergroundMine20", LocationKind.Mine); s.Frames(1);
        f.QiGems += 10; s.Settle();
        Assert.Equal(3.5, s.For(f, "tao-da-quy-qi").Sum(x => x.Points), 1);   // khớp kết quả thử trong game
    }

    [Fact]
    public void CjbThem2DaQuyQi_TrongMo_LotVaoHanMuc_GhiRoLaGioiHan()
    {
        var (s, f) = Start(); f.Place("UndergroundMine20", LocationKind.Mine); s.Frames(1);
        f.QiGems += 2; s.Settle();
        Assert.Empty(s.For(f, "tao-da-quy-qi"));
    }

    [Fact]
    public void CjbThemDaQuyQi_SauKhiXongDonQiThat_PhanVuotVanBiBat()
    {
        var (s, f) = Start();
        s.QiClaim(f, 20); f.QiGems += 20; s.Frames(2);                 // nhận thưởng đơn thật
        f.QiGems += 60; s.Settle();                                     // rồi cheat thêm
        Assert.Equal(30.0, s.For(f, "tao-da-quy-qi").Sum(x => x.Points), 1);
    }

    // ---------- Kỹ năng ----------

    [Fact]
    public void CjbDatTrongTrotCapMuoi_MucCao()
    {
        var (s, f) = Start(); f.Levels[0] = 10; s.Settle();
        AssertCaught(s, f, "ky-nang", ScoreLevel.High);
        Assert.Equal(100.0, s.For(f, "ky-nang").Sum(x => x.Points), 1);
    }

    [Fact]
    public void CjbDatTatCaKyNangCapMuoi_MucRatCao()
    {
        var (s, f) = Start(); for (int i = 0; i < 5; i++) f.Levels[i] = 10; s.Settle();
        AssertCaught(s, f, "ky-nang", ScoreLevel.VeryHigh);
    }

    [Fact]
    public void CjbDatCaCapLanKinhNghiem_KinhNghiemNhayBiBat()
    {
        var (s, f) = Start(); f.Levels[3] = 10; f.Xp[3] = 15000; s.Settle();
        AssertCaught(s, f, "ky-nang", ScoreLevel.High);
    }

    // ---------- Di chuyển ----------

    [Fact]
    public void CjbDichChuyen5Lan_BiTinhMoiLan()
    {
        var (s, f) = Start();
        for (int i = 0; i < 5; i++) { f.X += 3000; f.Y += 800; s.Seconds(3); }
        Assert.Equal(5, s.For(f, "di-chuyen").Count);
        Assert.True(s.Peak(f) >= ScoreLevel.Low);
    }

    [Fact]
    public void CjbTangToc_ChayLienTuc30Giay_BiBat()
    {
        var (s, f) = Start(); s.Walk(f, 16.5, 30); s.Settle();
        AssertCaught(s, f, "di-chuyen", ScoreLevel.Low);
    }

    [Fact]
    public void CjbDiXuyenTuong_20Giay_BiBat()
    {
        var (s, f) = Start(); f.Place("Town", LocationKind.Outdoors); s.Frames(1);
        f.InsideWall = true; s.Walk(f, 5.5, 20); s.Settle();
        AssertCaught(s, f, "di-chuyen", ScoreLevel.Low);
    }

    // ---------- Óc chó vàng (số chung của đội, chỉ cảnh báo host) ----------

    [Fact]
    public void CjbThem30OcChoVang_HostNhanCanhBao_KhongAiBiCongDiem()
    {
        var (s, f) = Start(); s.WalnutFound += 30; s.WalnutBalance += 30; s.Settle();
        var alert = Assert.Single(s.WalnutAlerts);
        Assert.Equal("walnut-trace", alert.Kind);
        Assert.Equal(0, s.Score(f), 3);
    }

    [Fact]
    public void CjbChiThemSoOcChoDangCo_CanhBaoSoDangCo()
    {
        var (s, f) = Start(); s.WalnutFound = 40; s.WalnutBalance = 40; s.WalnutKeys.AddRange(Enumerable.Range(0, 40).Select(i => "Bush_X_" + i));
        s.Seconds(5);
        s.WalnutBalance += 25; s.Settle();
        Assert.Contains(s.WalnutAlerts, a => a.Kind == "walnut-balance");
    }

    [Fact]
    public void CjbDayOcChoVuot135_CanhBaoVuotMuc()
    {
        var (s, f) = Start(); s.WalnutFound = 130; s.WalnutBalance = 130; s.WalnutKeys.AddRange(Enumerable.Range(0, 130).Select(i => "Bush_X_" + i));
        s.Seconds(5);
        s.WalnutFound = 200; s.WalnutBalance = 200; s.Settle();
        Assert.Contains(s.WalnutAlerts, a => a.Kind == "walnut-max");
    }

    // ---------- Kết hợp và độ bền ----------

    [Fact]
    public void CheatKetHopNhieuLoai_BiBatBangNhieuLuat_MucRatCao()
    {
        var (s, f) = Start();
        f.Money += 50_000; f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        f.Add("(O)337", "Iridium Bar", 20, 1500, -15); f.QiGems += 50; f.Levels[3] = 10; s.Settle();
        var rules = s.For(f).Select(x => x.RuleId).Distinct().ToList();
        Assert.Contains("tao-tien", rules); Assert.Contains("tao-do", rules);
        Assert.Contains("tao-da-quy-qi", rules); Assert.Contains("ky-nang", rules);
        Assert.Equal(ScoreLevel.VeryHigh, s.Peak(f));
    }

    [Fact]
    public void ChoiBinhThuongMotLucRoiMoiCheat_VanBiBat()
    {
        var (s, f) = Start();
        for (int i = 0; i < 20; i++)                                   // 20 lần bán đồ hợp lệ trước đó
        {
            f.Set("(O)24", "Parsnip", 10, 35, -75); s.Rebase(f);
            f.Remove("(O)24", 10); f.Money += 350; s.Frames(2);
        }
        s.Settle();
        Assert.Empty(s.For(f));
        f.Money += 30_000; s.Settle();
        AssertCaught(s, f, "tao-tien", ScoreLevel.High);
    }

    [Fact]
    public void HaiNguoiChoi_MotNguoiCheatMotNguoiBinhThuong_ChiBatDungNguoi()
    {
        var s = new Sim();
        var cheat = s.Join(3, "nhi");
        var good = s.Join(4, "huy");
        s.Seconds(5);
        cheat.Money += 80_000;
        good.Set("(O)24", "Parsnip", 20, 35, -75); s.Frames(1);
        good.Remove("(O)24", 20); good.Money += 700;
        s.Settle();
        Assert.True(s.Peak(cheat) >= ScoreLevel.VeryHigh);
        Assert.Empty(s.For(good));
        Assert.Equal(ScoreLevel.None, s.Level(good));
    }

    [Fact]
    public void CheatRoiRoiMang_VaoLai_KhongBiTinhLaiNhungMocMoiVanBatCheatMoi()
    {
        var s = new Sim();
        var f = s.Join(3, "nhi"); s.Seconds(5);
        f.Money += 100_000; s.Settle();
        Assert.True(s.Level(f) >= ScoreLevel.High);
        s.Leave(f); s.Engine.Scorer.Reset(f.Id);
        var back = s.Join(3, "nhi"); s.Settle();                        // vào lại với 100.500g đã có sẵn: lấy làm mốc
        Assert.Equal(ScoreLevel.None, s.Level(back));
        back.Money += 40_000; s.Settle();                               // cheat thêm sau khi vào lại
        Assert.True(s.Peak(back) >= ScoreLevel.High);                   // 40.000g là 80 điểm: mức cao
    }

    [Fact]
    public void ModNghiVan_CjbTrongDanhSachMod_ChiCanhBao_KhongPhaiBangChungGianLan()
    {
        var mods = new[]
        {
            new PeerMod("Pathoschild.ContentPatcher", "Content Patcher", "2.0"),
            new PeerMod("CJBok.CheatsMenu", "CJB Cheats Menu", "1.35"),
            new PeerMod("Nhanh.StardewValleyGuard", "Stardew Valley Guard", "0.1"),
        };
        var found = ModSuspicion.Find(mods, ModSuspicion.DefaultIds, ModSuspicion.DefaultNameParts);
        Assert.Equal("CJBok.CheatsMenu", Assert.Single(found).Id);
        var s = new Sim(); var f = s.Join(3, "nhi"); s.Settle();
        Assert.Equal(0, s.Score(f), 3);                                 // có mod cheat nhưng chưa làm gì: không điểm
    }
}
