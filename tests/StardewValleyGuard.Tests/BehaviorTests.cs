using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

public class SkillTests
{
    private const long Nhi = 3;
    private const int Step = 30;

    private static PlayerSample S(long tick, int[] levels, int[] xp) => new()
    {
        FarmerId = Nhi, Name = "nhi", Tick = tick, GameDay = 3, TimeOfDay = 900, Location = "Farm",
        SkillLevels = levels, SkillXp = xp,
    };

    private static List<Finding> Run(GuardEngine e, params PlayerSample[] frames)
    {
        var all = new List<Finding>();
        foreach (var f in frames) { e.BeginRound(new WorldSample(), f.Tick); all.AddRange(e.Observe(f).Findings); }
        var last = frames[^1];
        for (int i = 1; i <= 8; i++)
        {
            var p = S(last.Tick + i * Step, last.SkillLevels.ToArray(), last.SkillXp.ToArray());
            e.BeginRound(new WorldSample(), p.Tick); all.AddRange(e.Observe(p).Findings);
        }
        return all.Where(f => f.RuleId == "ky-nang").ToList();
    }

    [Theory]
    [InlineData(0, 0)] [InlineData(99, 0)] [InlineData(100, 1)] [InlineData(379, 1)] [InlineData(380, 2)]
    [InlineData(14999, 9)] [InlineData(15000, 10)] [InlineData(99999, 10)]
    public void LevelFromXp_TheoBangCuaGame(int xp, int level) => Assert.Equal(level, SkillMath.LevelFromXp(xp));

    [Fact]
    public void ChoiBinhThuong_LenCapKhiDuKinhNghiem_KhongBiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        var f = Run(e,
            S(0, new[] { 1, 0, 0, 0, 0 }, new[] { 150, 0, 0, 0, 0 }),
            S(Step, new[] { 1, 0, 0, 0, 0 }, new[] { 370, 0, 0, 0, 0 }),
            S(2 * Step, new[] { 2, 0, 0, 0, 0 }, new[] { 385, 0, 0, 0, 0 }));      // vượt 380: lên cấp 2
        Assert.Empty(f);
    }

    [Fact]
    public void CjbDatThangCapMuoi_KhongTangKinhNghiem_BiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        var f = Run(e,
            S(0, new[] { 2, 3, 1, 4, 0 }, new[] { 400, 800, 120, 1400, 5 }),
            S(Step, new[] { 10, 3, 1, 4, 0 }, new[] { 400, 800, 120, 1400, 5 }));    // trồng trọt 2 → 10, kinh nghiệm không đổi
        var finding = Assert.Single(f);
        Assert.Equal(80, finding.Points, 3);                                       // vượt 8 cấp × 10 điểm
        Assert.Contains("trồng trọt", finding.Summary);
    }

    [Fact]
    public void KinhNghiemDenSauCap_TrongHanCho_KhongBiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        var f = Run(e,
            S(0, new[] { 0, 0, 0, 0, 0 }, new[] { 90, 0, 0, 0, 0 }),
            S(Step, new[] { 1, 0, 0, 0, 0 }, new[] { 90, 0, 0, 0, 0 }),            // cấp tới trước kinh nghiệm (hai trường đồng bộ riêng)
            S(2 * Step, new[] { 1, 0, 0, 0, 0 }, new[] { 110, 0, 0, 0, 0 }));
        Assert.Empty(f);
    }

    [Fact]
    public void SaveCuDaLechSan_LayLamMoc_KhongBao_NhungCheatMoiVanBiBat()
    {
        var e = new GuardEngine(new GuardOptions());
        var f = Run(e,
            S(0, new[] { 10, 0, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0 }),                // đã lệch từ trước
            S(Step, new[] { 10, 0, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0 }));
        Assert.Empty(f);
        var f2 = Run(e, S(10 * Step, new[] { 10, 9, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0 }));    // câu cá 0 → 9
        Assert.Single(f2);
    }

    [Fact]
    public void KinhNghiemNhayBatThuong_BiBat_KhongBaoNeuTangBinhThuong()
    {
        var e = new GuardEngine(new GuardOptions());
        var f = Run(e,
            S(0, new[] { 0, 0, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0 }),
            S(Step, new[] { 1, 0, 0, 0, 0 }, new[] { 120, 0, 0, 0, 0 }),            // +120: bình thường
            S(2 * Step, new[] { 6, 0, 0, 0, 0 }, new[] { 3300, 0, 0, 0, 0 }));      // +3180 trong 0,5 giây: đặt thẳng kinh nghiệm
        var finding = Assert.Single(f);
        Assert.Equal(3180 / 150.0, finding.Points, 3);
    }

    [Fact]
    public void TatLuat_KhongBatGi()
    {
        var e = new GuardEngine(new GuardOptions { EnableSkillRule = false });
        Assert.Empty(Run(e, S(0, new[] { 0, 0, 0, 0, 0 }, new[] { 0, 0, 0, 0, 0 }), S(Step, new[] { 10, 10, 10, 10, 10 }, new[] { 0, 0, 0, 0, 0 })));
    }

    [Fact]
    public void KhongCoThongTinKyNang_BoQua()
    {
        var e = new GuardEngine(new GuardOptions());
        var frames = new[] { new PlayerSample { FarmerId = Nhi, Name = "nhi", Tick = 0 }, new PlayerSample { FarmerId = Nhi, Name = "nhi", Tick = Step } };
        foreach (var f in frames) { e.BeginRound(new WorldSample(), f.Tick); Assert.Empty(e.Observe(f).Findings); }
    }
}

public class MovementTests
{
    private const long Nhi = 3;
    private const int Step = 30;

    private static PlayerSample P(long tick, float x, float y, string loc = "Farm", bool mounted = false, bool wall = false) => new()
    {
        FarmerId = Nhi, Name = "nhi", Tick = tick, GameDay = 3, TimeOfDay = 900, Location = loc,
        HasPosition = true, PosX = x, PosY = y, Mounted = mounted, InsideWall = wall,
    };

    private static List<Finding> Run(GuardEngine e, params PlayerSample[] frames)
    {
        var all = new List<Finding>();
        foreach (var f in frames) { e.BeginRound(new WorldSample(), f.Tick); all.AddRange(e.Observe(f).Findings); }
        return all.Where(f => f.RuleId == "di-chuyen").ToList();
    }

    /// <summary>Đi thẳng với tốc độ pixel mỗi tick cho trước, đủ <paramref name="count"/> lần chụp.</summary>
    private static PlayerSample[] Walk(double pxPerTick, int count, string loc = "Farm", bool mounted = false, bool wall = false, long start = 0)
    {
        var l = new List<PlayerSample>();
        for (int i = 0; i <= count; i++) l.Add(P(start + i * Step, (float)(100 + pxPerTick * Step * i), 100, loc, mounted, wall));
        return l.ToArray();
    }

    [Fact]
    public void DiBoBinhThuong_KhongBiBat() => Assert.Empty(Run(new GuardEngine(new GuardOptions()), Walk(5.5, 20)));

    [Fact]
    public void DiBoCoThuocTangToc_TrongGioiHan_KhongBiBat() => Assert.Empty(Run(new GuardEngine(new GuardOptions()), Walk(9, 20)));   // chạy 5,5 + buff thức ăn tối đa khoảng 9

    [Fact]
    public void CuoiNgua_TocDoCaoHonDiBo_KhongBiBat() =>
        Assert.Empty(Run(new GuardEngine(new GuardOptions()), Walk(15, 20, mounted: true)));   // ngựa 10,6 + buff tối đa khoảng 15

    [Fact]
    public void ChayQuaNhanhKeoDai_BiBatSauNhieuLanChup()
    {
        var f = Run(new GuardEngine(new GuardOptions()), Walk(16.5, 10));                // cheat tăng tốc +10 trên đi bộ
        Assert.NotEmpty(f);
        Assert.All(f, x => Assert.Contains("chạy nhanh", x.Summary));
    }

    [Fact]
    public void VuotTocDoMotLan_KhongDuChuoi_KhongBiBat()
    {
        var frames = new List<PlayerSample>(Walk(5.5, 3));
        frames.Add(P(4 * Step, 100 + 5.5f * Step * 3 + 15 * Step, 100));                  // một lần chụp 15 pixel mỗi tick
        frames.AddRange(Walk(5.5, 3, start: 5 * Step).Select(p => P(p.Tick, p.PosX + 2000, p.PosY)));
        Assert.Empty(Run(new GuardEngine(new GuardOptions()), frames.ToArray()));
    }

    [Fact]
    public void DichChuyenTrongCungDiaDiem_BiBat()
    {
        var f = Run(new GuardEngine(new GuardOptions()), P(0, 100, 100), P(Step, 100, 100), P(2 * Step, 2300, 1500), P(3 * Step, 2300, 1500));
        var finding = Assert.Single(f);
        Assert.Contains("dịch chuyển", finding.Summary);
        Assert.Equal(3, finding.Points);
    }

    [Fact]
    public void DoiDiaDiem_KhongBaoGioBiTinh()
    {
        var f = Run(new GuardEngine(new GuardOptions()), P(0, 100, 100, "Farm"), P(Step, 3000, 3000, "Town"), P(2 * Step, 100, 100, "Farm"));
        Assert.Empty(f);
    }

    [Fact]
    public void ChupCachNhauQuaLau_KhongSoSanh()
    {
        var f = Run(new GuardEngine(new GuardOptions()), P(0, 100, 100), P(900, 5000, 3000));   // 900 tick = 15 giây, mạng lag
        Assert.Empty(f);
    }

    [Fact]
    public void DiXuyenTuong_NhieuLanChupLienTiep_BiBat()
    {
        var f = Run(new GuardEngine(new GuardOptions()), Walk(5.5, 8, wall: true));
        Assert.NotEmpty(f);
        Assert.All(f, x => Assert.Contains("xuyên", x.Summary));
    }

    [Fact]
    public void KetTrongTuongKhongDiChuyen_KhongBiBat() =>
        Assert.Empty(Run(new GuardEngine(new GuardOptions()), Enumerable.Range(0, 12).Select(i => P(i * Step, 100, 100, wall: true)).ToArray()));

    [Fact]
    public void ChamTuongRoiRaKhoi_KhongBiBat()
    {
        var frames = new List<PlayerSample>();
        for (int i = 0; i < 12; i++) frames.Add(P(i * Step, 100 + 165f * i, 100, wall: i % 3 == 0));  // lúc trong lúc ngoài
        Assert.Empty(Run(new GuardEngine(new GuardOptions()), frames.ToArray()));
    }

    [Fact]
    public void TatLuat_KhongBatGi() =>
        Assert.Empty(Run(new GuardEngine(new GuardOptions { EnableMovementRule = false }), P(0, 100, 100), P(Step, 5000, 3000)));

    [Fact]
    public void KhongCoViTri_BoQua()
    {
        var e = new GuardEngine(new GuardOptions());
        foreach (var f in new[] { new PlayerSample { FarmerId = Nhi, Name = "nhi", Tick = 0 }, new PlayerSample { FarmerId = Nhi, Name = "nhi", Tick = Step } })
        { e.BeginRound(new WorldSample(), f.Tick); Assert.Empty(e.Observe(f).Findings); }
    }
}
