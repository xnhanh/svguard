using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

public class WalnutTests
{
    private static WalnutSample S(long tick, int found, int balance, string[]? keys = null, Dictionary<string, int>? limited = null,
        bool parrot = false, bool coconut = false, int buried = 0) => new()
    {
        Tick = tick, GameDay = 10, Found = found, Balance = balance, ParrotActivated = parrot, CoconutCracked = coconut,
        TrackerKeys = keys ?? new string[0], LimitedDrops = limited ?? new Dictionary<string, int>(), BuriedCount = buried,
    };

    private static List<WalnutAlert> Run(GuardEngine e, params WalnutSample[] samples)
    {
        var all = new List<WalnutAlert>();
        foreach (var s in samples) all.AddRange(e.ObserveWalnuts(s));
        return all;
    }

    /// <summary>Chụp lặp lại mẫu cuối tới sau thời gian chờ.</summary>
    private static IEnumerable<WalnutSample> Hold(WalnutSample last, int frames = 25) =>
        Enumerable.Range(1, frames).Select(i => new WalnutSample
        {
            Tick = last.Tick + i * 30, GameDay = last.GameDay, Found = last.Found, Balance = last.Balance, ParrotActivated = last.ParrotActivated,
            CoconutCracked = last.CoconutCracked, TrackerKeys = last.TrackerKeys, LimitedDrops = last.LimitedDrops, BuriedCount = last.BuriedCount,
        });

    private static List<WalnutAlert> RunHold(GuardEngine e, params WalnutSample[] samples)
    {
        var all = Run(e, samples);
        all.AddRange(Run(e, Hold(samples[^1]).ToArray()));
        return all;
    }

    [Fact]
    public void CjbThemNhieuOcCho_KhongCoDauVet_CanhBaoHost()
    {
        var e = new GuardEngine(new GuardOptions());
        var alerts = RunHold(e, S(0, 20, 20, new[] { "Bush_IslandNorth_13_33" }), S(30, 60, 60, new[] { "Bush_IslandNorth_13_33" }));
        var a = Assert.Single(alerts);
        Assert.Equal("walnut-trace", a.Kind);
        Assert.Contains("không xác định được ai", a.Explanation);
    }

    [Fact]
    public void NhatQuaHopLe_CoKhoaThuThap_KhongCanhBao()
    {
        var e = new GuardEngine(new GuardOptions());
        var k0 = new[] { "Bush_IslandNorth_13_33" };
        var k1 = new[] { "Bush_IslandNorth_13_33", "IslandGourmand1" };
        var alerts = RunHold(e, S(0, 1, 1, k0), S(30, 1, 1, k1), S(60, 6, 6, k1));   // phần thưởng Gourmand: 5 quả
        Assert.Empty(alerts);
    }

    [Fact]
    public void QuaRoiCoGioiHan_MusselStone_KhongCanhBao()
    {
        var e = new GuardEngine(new GuardOptions());
        var alerts = RunHold(e,
            S(0, 0, 0),
            S(30, 0, 0, limited: new() { ["MusselStone"] = 5 }),
            S(60, 5, 5, limited: new() { ["MusselStone"] = 5 }));
        Assert.Empty(alerts);
    }

    [Fact]
    public void SoTangTruocKhoa_KhoaDenTrongHanCho_KhongCanhBao()
    {
        var e = new GuardEngine(new GuardOptions { WalnutKeylessAllowance = 0, WalnutSlack = 0 });
        var alerts = RunHold(e,
            S(0, 0, 0),
            S(30, 5, 5),                                                 // số tăng trước (hai trường đồng bộ khác nhau)
            S(120, 5, 5, new[] { "IslandGourmand1" }));                  // khóa đến sau 90 tick
        Assert.Empty(alerts);
    }

    [Fact]
    public void KhoaDenQuaMuonSauHanCho_CanhBao()
    {
        var e = new GuardEngine(new GuardOptions { WalnutKeylessAllowance = 0, WalnutSlack = 0 });
        var alerts = new List<WalnutAlert>();
        alerts.AddRange(Run(e, S(0, 0, 0), S(30, 5, 5)));
        alerts.AddRange(Run(e, Hold(S(30, 5, 5), 30).ToArray()));         // 900 tick > WalnutGraceTicks
        Assert.Single(alerts);
    }

    [Fact]
    public void TieuOcChoOCuaHangQi_KhongCanhBao()
    {
        var e = new GuardEngine(new GuardOptions());
        var alerts = RunHold(e, S(0, 40, 40), S(30, 40, 30), S(60, 40, 10));   // cửa hàng Qi: số đang có giảm, số tìm thấy giữ nguyên
        Assert.Empty(alerts);
    }

    [Fact]
    public void ChiTangSoDangCo_KhongTangSoTimThay_CanhBao()
    {
        var e = new GuardEngine(new GuardOptions());
        var alerts = RunHold(e, S(0, 40, 10), S(30, 40, 30));                  // đang có +20 mà số tìm thấy không đổi
        var a = Assert.Single(alerts);
        Assert.Equal("walnut-balance", a.Kind);
    }

    [Fact]
    public void VuotMucToiDa_CanhBaoMotLan()
    {
        var e = new GuardEngine(new GuardOptions());
        var keys = Enumerable.Range(0, 130).Select(i => "Bush_X_" + i).ToArray();
        var alerts = RunHold(e, S(0, 130, 130, keys), S(30, 136, 136, keys));
        Assert.Single(alerts.Where(a => a.Kind == "walnut-max"));
        // 135 là mức hợp lệ: chồng cuối 6 quả khi đang ở 129
        var e2 = new GuardEngine(new GuardOptions());
        Assert.DoesNotContain(RunHold(e2, S(0, 129, 129, keys), S(30, 135, 135, keys)), a => a.Kind == "walnut-max");
    }

    [Fact]
    public void MuaGoldenParrotBangVang_SoNhayLen130_KhongCanhBao()
    {
        var e = new GuardEngine(new GuardOptions());
        var alerts = RunHold(e, S(0, 20, 5, new[] { "Bush_IslandNorth_13_33" }),
            S(30, 130, 115, new[] { "Bush_IslandNorth_13_33" }, parrot: true));
        Assert.Empty(alerts);
    }

    [Fact]
    public void SaveCuCoSanPhanVuot_KhongBaoLai_NhungCheatMoiVanBiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        var alerts = new List<WalnutAlert>();
        alerts.AddRange(Run(e, S(0, 90, 90)));                                // lần chụp đầu: đã vượt dấu vết 78 quả, lấy làm mốc
        alerts.AddRange(Run(e, Hold(S(0, 90, 90), 25).ToArray()));
        Assert.Empty(alerts);
        alerts.AddRange(Run(e, S(1000, 115, 115)));                            // +25 mới, không dấu vết
        alerts.AddRange(Run(e, Hold(S(1000, 115, 115), 25).ToArray()));
        Assert.Single(alerts);
    }

    [Fact]
    public void CheatNho_TrongPhanChoPhep_KhongBiBat_GioiHanDaGhiTrongDocs()
    {
        var e = new GuardEngine(new GuardOptions());                           // cho phép 12 quả không dấu vết
        var alerts = RunHold(e, S(0, 0, 0), S(30, 10, 10));
        Assert.Empty(alerts);
    }

    [Fact]
    public void QuaTungDaoGolden_CoconutCracked_CongThemMotQua()
    {
        var e = new GuardEngine(new GuardOptions { WalnutKeylessAllowance = 0, WalnutSlack = 0 });
        var alerts = RunHold(e, S(0, 0, 0), S(30, 1, 1, coconut: true));
        Assert.Empty(alerts);
    }

    [Fact]
    public void TatTheoDoi_KhongCanhBao()
    {
        var e = new GuardEngine(new GuardOptions { EnableWalnutMonitor = false });
        Assert.Empty(RunHold(e, S(0, 0, 0), S(30, 99, 99)));
    }
}

public class OrderMoneyAndBuildingTests
{
    private const long Bob = 2;
    private const int Step = 30;

    private static PlayerSample P(long tick, int money, string loc = "Town", params ItemStack[] items) => new()
    {
        FarmerId = Bob, Name = "Bob", Tick = tick, GameDay = 5, TimeOfDay = 900, Money = money, Location = loc,
        Items = items.Where(i => i.Count > 0).ToDictionary(i => i.Id),
    };

    private static List<Finding> Play(GuardEngine e, IEnumerable<(PlayerSample p, WorldSample? w)> frames, int idle = 12)
    {
        var all = new List<Finding>();
        PlayerSample? last = null;
        foreach (var (p, w) in frames) { e.BeginRound(w ?? new WorldSample(), p.Tick); all.AddRange(e.Observe(p).Findings); last = p; }
        for (int i = 1; i <= idle && last != null; i++)
        {
            var p = P(last.Tick + i * Step, last.Money, last.Location, last.Items.Values.ToArray());
            e.BeginRound(new WorldSample(), p.Tick); all.AddRange(e.Observe(p).Findings);
        }
        return all;
    }

    [Fact]
    public void TienThuongDonDacBiet_KhopNguon_KhongBiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        e.BeginRound(new WorldSample(), 0); e.Observe(P(0, 1000));
        e.NotifyOrderMoney(Bob, 5000, 10);
        var f = Play(e, new[] { (P(Step, 6000), (WorldSample?)null) });
        Assert.Empty(f);
    }

    [Fact]
    public void TienThuongDenTruocKhiTienTang_VaTienDenTruocNguon_DeuGhepDuoc()
    {
        var e = new GuardEngine(new GuardOptions());
        e.BeginRound(new WorldSample(), 0); e.Observe(P(0, 1000));
        e.BeginRound(new WorldSample(), Step); e.Observe(P(Step, 6000));        // tiền tăng trước
        e.NotifyOrderMoney(Bob, 5000, Step + 30);                               // nguồn đến sau 30 tick
        var f = Play(e, new[] { (P(2 * Step, 6000), (WorldSample?)null) });
        Assert.Empty(f);
    }

    [Fact]
    public void CheatTienSauKhiNhanThuongDon_PhanVuotBiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        e.BeginRound(new WorldSample(), 0); e.Observe(P(0, 1000));
        e.NotifyOrderMoney(Bob, 5000, 10);
        var f = Play(e, new[] { (P(Step, 106000), (WorldSample?)null) });       // thưởng 5.000 + cheat 100.000
        var finding = Assert.Single(f);
        Assert.Contains("100.000g", finding.Summary);
    }

    [Fact]
    public void LayDoTuKhoDauRaCongTrinh_Mill_JunimoHut_KhongBiBat()
    {
        var flour = new ItemStack { Id = "(O)246", Name = "Wheat Flour", Count = 20, TotalValue = 20 * 50, Category = -26 };
        var before = new WorldSample();
        before.Locations["Farm"] = new LocationItems { Containers = { ["(O)246"] = 20 } };
        var after = new WorldSample();
        after.Locations["Farm"] = new LocationItems();
        var e = new GuardEngine(new GuardOptions());
        var f = Play(e, new[] { (P(0, 100, "Farm"), (WorldSample?)before), (P(Step, 100, "Farm", flour), (WorldSample?)after) });
        Assert.Empty(f);
    }

    [Fact]
    public void LayCaTuAoCa_FishPondOutput_KhongBiBat()
    {
        var roe = new ItemStack { Id = "(O)812", Name = "Roe", Count = 3, TotalValue = 3 * 30, Category = -23 };
        var before = new WorldSample();
        before.Locations["Farm"] = new LocationItems { Machines = { ["(O)812"] = 3 } };
        var after = new WorldSample();
        after.Locations["Farm"] = new LocationItems();
        var e = new GuardEngine(new GuardOptions());
        var f = Play(e, new[] { (P(0, 100, "Farm"), (WorldSample?)before), (P(Step, 100, "Farm", roe), (WorldSample?)after) });
        Assert.Empty(f);
    }
}
