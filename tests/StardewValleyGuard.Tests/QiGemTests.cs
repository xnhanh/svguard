using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

/// <summary>Luật Đá quý của Qi: ca gian lận (CJB) và các ca hợp lệ (xong đơn Qi, tiêu ở cửa hàng Qi, nhặt đồ rơi).</summary>
public class QiGemTests
{
    private const long Alice = 1;
    private const long Bob = 2;
    private const int Step = 30;

    /// <summary>Tắt hạn mức nhặt nhỏ để các test về nguồn đơn Qi so khớp đúng từng viên.</summary>
    private static GuardOptions Strict() => new() { QiGemLootAllowancePerSecond = 0 };

    private sealed class Scenario
    {
        public readonly GuardEngine Engine;
        public readonly List<Finding> Findings = new();
        private long _tick;

        public Scenario(GuardOptions? options = null) => Engine = new GuardEngine(options ?? Strict());

        public long Tick => _tick;

        /// <summary>Một vòng chụp tại <paramref name="tick"/>: mỗi người trong <paramref name="gems"/> có chừng đó Đá quý.</summary>
        public void Frame(long tick, WorldSample? world = null, string location = "UndergroundMine5", params (long id, int gems)[] gems)
        {
            _tick = tick;
            Engine.BeginRound(world ?? new WorldSample(), tick);
            foreach (var (id, g) in gems)
            {
                var sample = new PlayerSample
                {
                    FarmerId = id, Name = id == Alice ? "Alice" : "Bob", Tick = tick, GameDay = 5, TimeOfDay = 900,
                    Money = 500, Location = location, QiGems = g,
                };
                Findings.AddRange(Engine.Observe(sample).Findings);
            }
        }

        /// <summary>Chụp lặp lại cùng số Đá quý tới <paramref name="untilTick"/> để các khoản quá hạn chờ được tính điểm.</summary>
        public void Idle(long untilTick, params (long id, int gems)[] gems)
        {
            for (long t = _tick + Step; t <= untilTick; t += Step) Frame(t, null, "UndergroundMine5", gems);
        }
    }

    private static List<Finding> Gem(Scenario s) => s.Findings.Where(f => f.RuleId == "tao-da-quy-qi").ToList();

    [Fact]
    public void CjbThemDaQuyQi_BiBat()
    {
        var s = new Scenario(new GuardOptions());
        s.Frame(0, gems: (Bob, 0));
        s.Frame(Step, gems: (Bob, 100));
        s.Idle(Step + 400, (Bob, 100));

        var f = Assert.Single(Gem(s));
        Assert.Equal(97 * 0.5, f.Points, 3);        // 100 viên, trừ 3 viên hạn mức nhặt nhỏ, × 0,5 điểm
        Assert.Contains("+97", f.Summary);
        Assert.Equal(ScoreLevel.High, s.Engine.Scorer.GetLevel(Bob, s.Tick, 5));
    }

    [Fact]
    public void LanChupDau_ChiLamMoc_KhongBiBat()
    {
        var s = new Scenario(new GuardOptions());
        s.Frame(0, gems: (Bob, 250));
        s.Idle(500, (Bob, 250));
        Assert.Empty(s.Findings);
    }

    [Fact]
    public void XongDonQi_NguonDenSauKhiTang_KhongBiBat()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 10));
        s.Frame(Step, gems: (Bob, 40));                       // +30 Đá quý
        s.Engine.NotifyQiGemClaim(Bob, 30, Step + 15, "đơn Qi");
        s.Frame(2 * Step, gems: (Bob, 40));
        s.Idle(600, (Bob, 40));
        Assert.Empty(Gem(s));
    }

    [Fact]
    public void XongDonQi_NguonDenTruocKhiTang_KhongBiBat()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 10));
        s.Engine.NotifyQiGemClaim(Bob, 30, 10, "đơn Qi");
        s.Frame(Step, gems: (Bob, 10));
        s.Frame(2 * Step, gems: (Bob, 40));
        s.Idle(600, (Bob, 40));
        Assert.Empty(Gem(s));
    }

    [Fact]
    public void XongDonQi_ThemCheatCungLuc_ChiBatPhanVuot()
    {
        var s = new Scenario(new GuardOptions { QiGemLootAllowancePerSecond = 0 });
        s.Frame(0, gems: (Bob, 0));
        s.Engine.NotifyQiGemClaim(Bob, 20, 10, "đơn Qi");
        s.Frame(Step, gems: (Bob, 70));                       // thưởng 20 + cheat 50
        s.Idle(Step + 400, (Bob, 70));

        var f = Assert.Single(Gem(s));
        Assert.Contains("+50", f.Summary);
        Assert.Equal(25.0, f.Points, 3);
    }

    [Fact]
    public void NguonCuaNguoiKhac_KhongCuuDuocNguoiNay()
    {
        var s = new Scenario();
        s.Frame(0, gems: new[] { (Alice, 0), (Bob, 0) });
        s.Engine.NotifyQiGemClaim(Alice, 20, 10, "đơn Qi");
        s.Frame(Step, gems: new[] { (Alice, 20), (Bob, 20) }); // Alice nhận thưởng thật, Bob tự thêm đúng số đó
        s.Idle(Step + 400, (Alice, 20), (Bob, 20));

        var f = Assert.Single(Gem(s));
        Assert.Equal(Bob, f.FarmerId);
    }

    [Fact]
    public void NguonChiDungMotLan()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 0));
        s.Engine.NotifyQiGemClaim(Bob, 20, 10, "đơn Qi");
        s.Frame(Step, gems: (Bob, 20));
        s.Frame(2 * Step, gems: (Bob, 40));                   // thêm 20 nữa, không còn nguồn
        s.Idle(2 * Step + 400, (Bob, 40));

        var f = Assert.Single(Gem(s));
        Assert.Contains("+20", f.Summary);
    }

    [Fact]
    public void NguonHetHan_KhongCuuDuocKhoanTangSau()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 0));
        s.Engine.NotifyQiGemClaim(Bob, 20, 0, "đơn Qi");
        s.Idle(900, (Bob, 0));                                // nguồn hết hạn (600 tick) mà chưa có khoản tăng nào
        s.Frame(930, gems: (Bob, 20));
        s.Idle(930 + 400, (Bob, 20));
        Assert.Single(Gem(s));
    }

    [Fact]
    public void NguonDenQuaMuonSauKhiHetHanCho_BiBat()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 0));
        s.Frame(Step, gems: (Bob, 20));
        s.Idle(Step + 400, (Bob, 20));                        // quá QiGemGraceTicks (300) mà chưa có nguồn
        s.Engine.NotifyQiGemClaim(Bob, 20, Step + 400, "đơn Qi");
        s.Frame(Step + 430, gems: (Bob, 20));
        Assert.Single(Gem(s));
    }

    [Fact]
    public void NguonDenTrongKhoangChoMang_KhongBiBat()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 0));
        s.Frame(Step, gems: (Bob, 20));
        s.Idle(Step + 240, (Bob, 20));                        // nguồn tới trễ 4 giây, vẫn trong hạn chờ 5 giây
        s.Engine.NotifyQiGemClaim(Bob, 20, Step + 240, "đơn Qi");
        s.Frame(Step + 270, gems: (Bob, 20));
        s.Idle(Step + 900, (Bob, 20));
        Assert.Empty(Gem(s));
    }

    [Fact]
    public void TieuDaQuyOCuaHangQi_KhongTinh()
    {
        var s = new Scenario(new GuardOptions());
        s.Frame(0, gems: (Bob, 100));
        s.Frame(Step, gems: (Bob, 40));                       // mua đồ ở cửa hàng Qi
        s.Frame(2 * Step, gems: (Bob, 0));                    // mua tiếp
        s.Idle(600, (Bob, 0));
        Assert.Empty(s.Findings);
    }

    [Fact]
    public void TieuRoiTangLai_KhongCoNguon_BiBat()
    {
        var s = new Scenario();
        s.Frame(0, gems: (Bob, 100));
        s.Frame(Step, gems: (Bob, 40));                       // tiêu 60: không tính
        s.Frame(2 * Step, gems: (Bob, 140));                  // +100 không nguồn
        s.Idle(2 * Step + 400, (Bob, 140));

        var f = Assert.Single(Gem(s));
        Assert.Contains("+100", f.Summary);
    }

    [Fact]
    public void NhatDaQuyRoiDuoiDat_KhopVoiDoRoi_KhongBiBat()
    {
        var s = new Scenario();
        var before = new WorldSample();
        before.Locations["UndergroundMine5"] = new LocationItems { Ground = { ["(O)858"] = 2 } };
        var after = new WorldSample();
        after.Locations["UndergroundMine5"] = new LocationItems();

        s.Frame(0, before, gems: (Bob, 10));
        s.Frame(Step, after, gems: (Bob, 12));                // đồ rơi biến mất, Đá quý +2
        s.Idle(600, (Bob, 12));
        Assert.Empty(Gem(s));
    }

    [Fact]
    public void DoRoiOCho_KhacKhongCuuDuoc()
    {
        var s = new Scenario();
        var before = new WorldSample();
        before.Locations["Farm"] = new LocationItems { Ground = { ["(O)858"] = 2 } };
        var after = new WorldSample();
        after.Locations["Farm"] = new LocationItems();

        s.Frame(0, before, "UndergroundMine5", (Bob, 10));
        s.Frame(Step, after, "UndergroundMine5", (Bob, 12));             // gem rơi ở Farm biến mất, nhưng Bob đứng ở Mines
        s.Idle(Step + 400, (Bob, 12));
        Assert.Single(Gem(s));
    }

    [Fact]
    public void HanMucNhatNho_BoQuaViecNhatQuaNhanh_NhungKhongCuuDuocLuongLon()
    {
        var small = new Scenario(new GuardOptions());          // mặc định: hạn mức 3 viên
        small.Frame(0, gems: (Bob, 0));
        small.Frame(Step, gems: (Bob, 2));                    // rock crab rơi 2 viên, nhặt ngay bằng nam châm
        small.Idle(Step + 400, (Bob, 2));
        Assert.Empty(Gem(small));

        var big = new Scenario(new GuardOptions());
        big.Frame(0, gems: (Bob, 0));
        big.Frame(Step, gems: (Bob, 40));
        big.Idle(Step + 400, (Bob, 40));
        var f = Assert.Single(Gem(big));
        Assert.Contains("+37", f.Summary);                    // 40 - 3 viên của hạn mức
    }

    [Theory]
    [InlineData("Farm")]
    [InlineData("Town")]
    [InlineData("Mine")]               // Mỏ ở sảnh vào (không phải tầng UndergroundMine)
    [InlineData("SkullCave")]
    public void NgoaiMo_CheatTungVienBiBat_KhongDuocMienHanMuc(string location)
    {
        var s = new Scenario(new GuardOptions());             // hạn mức mặc định bật, nhưng chỉ cho trong mỏ
        s.Frame(0, null, location, (Bob, 0));
        s.Frame(Step, null, location, (Bob, 2));              // chỉ +2 cũng bị tính
        for (long t = 2 * Step; t <= Step + 400; t += Step) s.Frame(t, null, location, (Bob, 2));

        var f = Assert.Single(Gem(s));
        Assert.Contains("+2", f.Summary);
        Assert.Equal(1.0, f.Points, 3);
    }

    [Theory]
    [InlineData("UndergroundMine5")]    // Mỏ
    [InlineData("UndergroundMine130")]  // Hang Sọ (cũng là MineShaft)
    [InlineData("UndergroundMine77377")]
    public void TrongMo_NhatLeTrongHanMucDuocMien_PhanVuotBiTinh(string location)
    {
        var s = new Scenario(new GuardOptions());
        s.Frame(0, null, location, (Bob, 0));
        s.Frame(Step, null, location, (Bob, 3));              // 3 viên = đúng hạn mức
        for (long t = 2 * Step; t <= Step + 400; t += Step) s.Frame(t, null, location, (Bob, 3));
        Assert.Empty(Gem(s));

        s.Frame(Step + 430, null, location, (Bob, 13));       // +10 ngay sau đó: hạn mức đã cạn
        for (long t = Step + 460; t <= Step + 900; t += Step) s.Frame(t, null, location, (Bob, 13));
        var f = Assert.Single(Gem(s));
        Assert.Contains("+10", f.Summary);
    }

    [Fact]
    public void TatMinesOnly_HanMucApDungMoiNoi_KeCaTrangTrai()
    {
        var s = new Scenario(new GuardOptions { QiGemLootAllowanceMinesOnly = false });
        s.Frame(0, null, "Farm", (Bob, 0));
        s.Frame(Step, null, "Farm", (Bob, 2));
        for (long t = 2 * Step; t <= Step + 400; t += Step) s.Frame(t, null, "Farm", (Bob, 2));
        Assert.Empty(Gem(s));
    }

    [Fact]
    public void SuKienDoi_CuuMoiNguoiDungSo_NhungKhongCuuSoLonHon()
    {
        var s = new Scenario();
        s.Frame(0, gems: new[] { (Alice, 0), (Bob, 0) });
        s.Engine.NotifyQiGemTeamGrant(new[] { Alice, Bob }, 5, 10);
        s.Frame(Step, gems: new[] { (Alice, 5), (Bob, 25) });  // Alice đúng 5; Bob 5 + 20 tự thêm
        s.Idle(Step + 400, (Alice, 5), (Bob, 25));

        var f = Assert.Single(Gem(s));
        Assert.Equal(Bob, f.FarmerId);
        Assert.Contains("+20", f.Summary);
    }

    [Fact]
    public void TatLuat_KhongBatGi()
    {
        var s = new Scenario(new GuardOptions { EnableQiGemRule = false });
        s.Frame(0, gems: (Bob, 0));
        s.Frame(Step, gems: (Bob, 999));
        s.Idle(Step + 400, (Bob, 999));
        Assert.Empty(Gem(s));
    }

    [Fact]
    public void TangDaQuyKhongAnhHuongLuatTienVaDo()
    {
        var s = new Scenario(new GuardOptions());
        s.Frame(0, gems: (Bob, 0));
        s.Frame(Step, gems: (Bob, 100));
        s.Idle(Step + 400, (Bob, 100));
        Assert.All(s.Findings, f => Assert.Equal("tao-da-quy-qi", f.RuleId));
    }
}
