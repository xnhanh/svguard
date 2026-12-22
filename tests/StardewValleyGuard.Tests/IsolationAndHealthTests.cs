using System;
using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using StardewValleyGuard.Tests.Simulation;
using Xunit;

namespace StardewValleyGuard.Tests;

/// <summary>Cô lập lỗi (một bước hay một người lỗi không làm dừng người khác) và kiểm tra dữ liệu đọc được cho svguard doctor.</summary>
public class IsolationAndHealthTests
{
    private sealed class BoomRule : IRule
    {
        public string Id => "boom";
        public Func<UnmatchedEvent, bool> When = _ => true;
        public Finding? Evaluate(UnmatchedEvent ev) => When(ev) ? throw new InvalidOperationException("hỏng giả lập") : null;
    }

    private static (Sim s, SimFarmer a, SimFarmer b) Start(BoomRule rule)
    {
        var s = new Sim(new GuardOptions());
        s.Engine.AddRule(rule);
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam");
        s.Seconds(5);
        return (s, a, b);
    }

    [Fact]
    public void LuatNemLoi_CacLuatKhacVaNguoiKhacVanChay()
    {
        var (s, a, b) = Start(new BoomRule());
        a.Money += 300_000; b.Money += 300_000; s.Settle();
        Assert.NotEmpty(s.For(a, "tao-tien")); Assert.NotEmpty(s.For(b, "tao-tien"));   // luật tiền vẫn bắt cả hai dù một luật khác lỗi
        Assert.Contains("luật boom", s.Engine.EngineErrors.Keys);
        Assert.True(s.Engine.EngineErrors["luật boom"].count >= 2);
    }

    [Fact]
    public void LoiChiXayRaVoiMotNguoi_NguoiKiaVanBiBat()
    {
        var rule = new BoomRule { When = ev => ev.FarmerId == 3 };
        var (s, a, b) = Start(rule);
        a.Money += 300_000; b.Money += 300_000; s.Settle();
        Assert.NotEmpty(s.For(b, "tao-tien"));
        Assert.NotEmpty(s.For(a, "tao-tien"));                                        // luật tiền riêng của nhi vẫn chạy: chỉ luật boom lỗi
        Assert.Contains("luật boom", s.Engine.EngineErrors.Keys);
    }

    [Fact]
    public void LoiMoiDuocBaoMotLan_KhongLapMoiTick()
    {
        var (s, a, b) = Start(new BoomRule());
        a.Money += 300_000; s.Settle();
        var first = s.Engine.TakeNewErrors();
        Assert.Single(first, e => e.step == "luật boom");
        Assert.Empty(s.Engine.TakeNewErrors());                                       // không có lỗi mới: không báo lại
        a.Money += 300_000; s.Seconds(5);                                              // thêm lỗi nhưng chưa tới mốc 100 lần
        Assert.Empty(s.Engine.TakeNewErrors());
    }

    [Fact]
    public void KhongCoLoi_KhongCoThongBaoLoi()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); s.Seconds(5); a.Money += 300_000; s.Settle();
        Assert.Empty(s.Engine.EngineErrors);
        Assert.Empty(s.Engine.TakeNewErrors());
    }

    // ---------- Kiểm tra dữ liệu đọc được ----------

    private static PlayerSample Full(bool shared = false) => new()
    {
        FarmerId = 3, Name = "nhi", HasPosition = true, HasBuffInfo = true, HasEnergyInfo = true, HasFriendshipInfo = true, HasToolInfo = true, HasProfessionInfo = true, MaxItems = 12, HouseUpgradeLevel = 0,
        SkillLevels = new[] { 0, 0, 0, 0, 0 }, SkillXp = new[] { 0, 0, 0, 0, 0 }, EventsSeenCount = 5, SeparateWallet = !shared,
        Items = new Dictionary<string, ItemStack> { ["(O)388"] = new ItemStack { Id = "(O)388", Name = "Wood", Count = 1 } },
    };

    [Fact]
    public void DuDuLieu_KhongCoLuatNaoKhongChay()
    {
        Assert.DoesNotContain(DataHealth.Evaluate(Full(), new GuardOptions()), i => i.Fatal);
    }

    [Fact]
    public void MatTungTruong_ChiLuatTuongUngBiBao()
    {
        var o = new GuardOptions();
        Assert.Contains(DataHealth.Evaluate(new PlayerSample { FarmerId = 3, Name = "nhi", HasPosition = true, SkillLevels = new[] { 0, 0, 0, 0, 0 }, SkillXp = new[] { 0, 0, 0, 0, 0 } }, o), i => i.Fatal && i.Rule == "nang-luong");
        var noBuff = Full() ; 
        var s2 = new PlayerSample { FarmerId = 3, Name = "nhi", HasPosition = true, HasBuffInfo = false, HasEnergyInfo = true, HasFriendshipInfo = true, HasToolInfo = true, HasProfessionInfo = true, MaxItems = 12, HouseUpgradeLevel = 0,
            SkillLevels = new[] { 0, 0, 0, 0, 0 }, SkillXp = new[] { 0, 0, 0, 0, 0 }, EventsSeenCount = 1 };
        var issues = DataHealth.Evaluate(s2, o).Where(i => i.Fatal).ToList();
        Assert.Single(issues);
        Assert.StartsWith("di-chuyen", issues[0].Rule);
    }

    [Fact]
    public void LuatDaTat_KhongBaoThieuDuLieu()
    {
        var o = new GuardOptions { EnableEnergyRule = false, EnableFriendshipRule = false, EnableToolUpgradeRule = false, EnableProfessionRule = false, EnableBuffSpeedRule = false, EnableMovementRule = false, EnableSkillRule = false, EnableBackpackRule = false, EnableHouseUpgradeRule = false };
        Assert.DoesNotContain(DataHealth.Evaluate(new PlayerSample { FarmerId = 3, Name = "nhi" }, o), i => i.Fatal);
    }

    [Fact]
    public void ViChung_LuuYNhungKhongPhaiLoiDoc()
    {
        var issues = DataHealth.Evaluate(Full(shared: true), new GuardOptions());
        Assert.Contains(issues, i => i.Rule == "tao-tien" && !i.Fatal);
        Assert.DoesNotContain(issues, i => i.Fatal);
    }

    [Fact]
    public void KhongDocDuocSuKien_LuuYKhongPhaiLoiNang()
    {
        var s = Full();
        var issues = DataHealth.Evaluate(new PlayerSample
        {
            FarmerId = 3, Name = "nhi", HasPosition = true, HasBuffInfo = true, HasEnergyInfo = true, HasFriendshipInfo = true, HasToolInfo = true, HasProfessionInfo = true, MaxItems = 12, HouseUpgradeLevel = 0,
            SkillLevels = s.SkillLevels, SkillXp = s.SkillXp, EventsSeenCount = -1, Items = s.Items,
        }, new GuardOptions());
        Assert.Contains(issues, i => i.Rule.StartsWith("tao-do") && !i.Fatal);
        Assert.DoesNotContain(issues, i => i.Fatal);
    }
}

public class EventGraceTests
{
    [Fact]
    public void VuaXemXongSuKien_DichChuyenKhongBiBat()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); a.EventsSeen = 5; s.Seconds(5);
        a.EventsSeen = 6;                  // sự kiện kết thúc
        a.X += 163 * 64;            // game đặt lại vị trí
        s.Seconds(3);
        Assert.Empty(s.For(a, "di-chuyen"));
    }

    [Fact]
    public void KhongCoSuKien_DichChuyenVanBiBat()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); s.Seconds(5);
        a.X += 163 * 64;
        s.Seconds(3);
        Assert.NotEmpty(s.For(a, "di-chuyen"));
    }
}

public class HiddenGraceTests
{
    [Fact]
    public void CatCanhXemLai_AnDuocBangHidden_KhongCanEventsSeen()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); s.Seconds(5);
        a.Hidden = true; a.X += 163 * 64; s.Seconds(3);      // vào cảnh: game đặt vị trí
        a.X -= 100 * 64; s.Seconds(3);                        // trong cảnh còn dịch chuyển nữa
        a.Hidden = false; a.X += 50 * 64; s.Seconds(2);       // vừa ra khỏi cảnh, đặt lại vị trí
        Assert.Empty(s.For(a, "di-chuyen"));
    }

    [Fact]
    public void AnQuaLau_KhongConTinNua()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); s.Seconds(5);
        a.Hidden = true; s.Seconds(60 * 11);
        a.X += 163 * 64; s.Seconds(3);
        Assert.NotEmpty(s.For(a, "di-chuyen"));
    }

    [Fact]
    public void HetAnLauHon5Giay_DichChuyenLaiBiBat()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); s.Seconds(5);
        a.Hidden = true; s.Seconds(3); a.Hidden = false; s.Seconds(10);
        a.X += 163 * 64; s.Seconds(3);
        Assert.NotEmpty(s.For(a, "di-chuyen"));
    }
}

public class HealthMonitorTests
{
    private static PlayerSample P(long tick, bool loaded, bool buff = true) => new()
    {
        FarmerId = 3, Name = "nhi", Tick = tick, HasPosition = loaded, HasBuffInfo = buff, HasEnergyInfo = true, HasFriendshipInfo = true, HasToolInfo = true, HasProfessionInfo = true,
        MaxItems = 12, HouseUpgradeLevel = 0, SkillLevels = new[] { 0, 0, 0, 0, 0 }, SkillXp = new[] { 0, 0, 0, 0, 0 }, EventsSeenCount = 1,
        Items = new Dictionary<string, ItemStack> { ["(O)388"] = new ItemStack { Id = "(O)388", Name = "Wood", Count = 1 } },
    };

    [Fact]
    public void NguoiMoiVao_ChuaCoDiaDiem_KeoDaiHonMuoiGiay_KhongCanhBao()
    {
        var m = new HealthMonitor(); var o = new GuardOptions();
        for (long t = 0; t < 60 * 40; t += 30) Assert.Null(m.Check(P(t, loaded: false), o));    // 40 giây còn đang tải
        Assert.Empty(m.Check(P(60 * 41, loaded: true), o)!);                                    // tải xong, đọc đủ: ổn ngay
    }

    [Fact]
    public void CoDiaDiemNhungThieuDuLieu_ChoMuoiGiayRoiMoiCanhBao()
    {
        var m = new HealthMonitor(); var o = new GuardOptions();
        Assert.Null(m.Check(P(1000, true, buff: false), o));
        Assert.Null(m.Check(P(1000 + 300, true, buff: false), o));
        var r = m.Check(P(1000 + 600, true, buff: false), o);
        Assert.NotNull(r); Assert.Contains(r!, i => i.Rule.StartsWith("di-chuyen"));
        Assert.Null(m.Check(P(1000 + 700, true, buff: false), o));                              // chỉ kết luận một lần
    }

    [Fact]
    public void DuLieuToiTruocHetCho_BaoOnNgay()
    {
        var m = new HealthMonitor(); var o = new GuardOptions();
        Assert.Null(m.Check(P(0, true, buff: false), o));
        Assert.Empty(m.Check(P(120, true), o)!);
    }

    [Fact]
    public void VaoLai_DuocKiemTraLai()
    {
        var m = new HealthMonitor(); var o = new GuardOptions();
        Assert.Empty(m.Check(P(0, true), o)!);
        Assert.Null(m.Check(P(30, true), o));
        m.Forget(3);
        Assert.Empty(m.Check(P(60, true), o)!);
    }
}

public class MenuTypingTests
{
    private static string Type(string s, bool dec = false, bool neg = false) { string t = ""; foreach (var c in s) t = MenuHelpers.TypeChar(t, c, dec, neg); return t; }

    [Fact] public void ChiNhanChuSo() => Assert.Equal("410", Type("4a1-0 g"));
    [Fact] public void SoLe_ChiMotDauCham() { Assert.Equal("1.5", Type("1.5.2", dec: true).Substring(0, 3)); Assert.Equal("15", Type("1.5", dec: false)); Assert.Equal("0.5", Type("0.5", dec: true)); }
    [Fact] public void DauTru_ChiODauVaKhiChoPhep() { Assert.Equal("-5", Type("-5-", neg: true)); Assert.Equal("5", Type("-5", neg: false)); }
    [Fact] public void GioiHanDoDai() => Assert.Equal(12, Type(new string('7', 30)).Length);

    [Fact]
    public void ParseKepTrongKhoang()
    {
        Assert.True(MenuHelpers.TryParseTyped("999999", 0, 20000, true, out var v)); Assert.Equal(20000, v);
        Assert.True(MenuHelpers.TryParseTyped("3", 10, 90, true, out v)); Assert.Equal(10, v);
        Assert.True(MenuHelpers.TryParseTyped("410", 0, 20000, true, out v)); Assert.Equal(410, v);
        Assert.True(MenuHelpers.TryParseTyped("2.5", 0, 10, false, out v)); Assert.Equal(2.5, v);
        Assert.True(MenuHelpers.TryParseTyped("2.6", 0, 10, true, out v)); Assert.Equal(3, v);
    }

    [Fact]
    public void ParseRongHayChiCoDau_GiuGiaTriCu()
    {
        Assert.False(MenuHelpers.TryParseTyped("", 0, 10, true, out _));
        Assert.False(MenuHelpers.TryParseTyped("-", -5, 10, true, out _));
        Assert.False(MenuHelpers.TryParseTyped(".", 0, 10, false, out _));
    }
}

public class ChestDefaultsTests
{
    [Fact]
    public void LayDoCheatKhoiRuong_BatSanKhiBatHuyNgam_NhungHuyNgamTatMacDinh()
    {
        var o = new GuardOptions();
        Assert.True(o.RevertTaintedChestItems);
        Assert.False(o.EnableStealthRevert);   // công tắc chung vẫn tắt: không phản ứng nào chạy nếu host chưa bật
    }
}

public class FineAllTests
{
    [Fact]
    public void MucChung_DungChoLuatChuaCoMucRieng_MucRiengThangMucChung()
    {
        var o = new GuardOptions { FineGoldAll = 25, FineGoldMovement = 70 };
        var e = new GuardEngine(o);
        Assert.Equal(70, e.FineGoldFor("di-chuyen"));
        Assert.Equal(25, e.FineGoldFor("nang-luong"));
        Assert.Equal(25, e.FineGoldFor("nang-nha"));
        Assert.Equal(10, new GuardEngine(new GuardOptions { FineGoldAll = 0 }).FineGoldFor("cay-lon-nhanh"));   // mặc định giữ nguyên
        Assert.Equal(0, new GuardEngine(new GuardOptions()).FineGoldFor("nang-luong"));
        var bad = new GuardOptions { FineGoldAll = -3 }; bad.Normalize();
        Assert.Equal(0, bad.FineGoldAll);
    }
}
