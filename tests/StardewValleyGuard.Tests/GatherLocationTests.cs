using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

/// <summary>Hạn mức thu thập và hệ số đồ kiếm được chỉ áp ở nơi món đó kiếm được; geode là nguồn hợp lệ ở mọi nơi.</summary>
public class GatherLocationTests
{
    private const long Nhi = 3;
    private const int Step = 30;

    private static ItemStack Stack(string id, string name, int count, double unit, int category, bool geode = false) =>
        new() { Id = id, Name = name, Count = count, TotalValue = (long)(unit * count), Category = category, IsGeode = geode };

    private static readonly ItemStack Empty = Stack("(O)0", "Empty", 0, 0, 0);

    private sealed class Run
    {
        public readonly GuardEngine Engine;
        public readonly List<Finding> Findings = new();
        private long _tick;

        public Run(GuardOptions? o = null) => Engine = new GuardEngine(o ?? new GuardOptions());

        public void Frame(long tick, LocationKind kind, string location, params ItemStack[] items)
        {
            _tick = tick;
            Engine.BeginRound(new WorldSample(), tick);
            var sample = new PlayerSample
            {
                FarmerId = Nhi, Name = "nhi", Tick = tick, GameDay = 7, TimeOfDay = 1000, Money = 500,
                Location = location, LocationKind = kind,
                Items = items.Where(i => i.Count > 0).ToDictionary(i => i.Id),
            };
            Findings.AddRange(Engine.Observe(sample).Findings);
        }

        /// <summary>Giữ nguyên đồ tới <paramref name="untilTick"/> để khoản chờ quá hạn được tính điểm.</summary>
        public void Idle(long untilTick, LocationKind kind, string location, params ItemStack[] items)
        {
            for (long t = _tick + Step; t <= untilTick; t += Step) Frame(t, kind, location, items);
        }
    }

    private static readonly ItemStack Diamond0 = Stack("(O)72", "Diamond", 0, 750, -2);
    private static ItemStack Diamonds(int n) => Stack("(O)72", "Diamond", n, 750, -2);

    [Fact]
    public void KimCuongTrongNha_BiTinhDuCaNamVien_HeSoMot()
    {
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "FarmHouse");
        r.Frame(Step, LocationKind.Indoors, "FarmHouse", Diamonds(5));
        r.Idle(Step + 300, LocationKind.Indoors, "FarmHouse", Diamonds(5));

        var f = Assert.Single(r.Findings);
        Assert.Contains("+5", f.Summary);
        Assert.Equal(5 * 750 / 500.0, f.Points, 3);   // 7,5 điểm, không còn hệ số 0,15 và không bị hạn mức nuốt
    }

    [Fact]
    public void KimCuongTrongMo_HanMucThuThapVanApDung()
    {
        var r = new Run();
        r.Frame(0, LocationKind.Mine, "UndergroundMine20");
        r.Frame(Step, LocationKind.Mine, "UndergroundMine20", Diamonds(5));
        r.Idle(Step + 300, LocationKind.Mine, "UndergroundMine20", Diamonds(5));

        var f = Assert.Single(r.Findings);
        Assert.Contains("+3", f.Summary);              // hạn mức 1.500g nuốt 2 viên, 3 viên còn lại hệ số 1
        Assert.Equal(3 * 750 / 500.0, f.Points, 3);
    }

    [Fact]
    public void KhoangSanRe_TrongNha_VanDungHeSoDoKiemDuoc_HoacHeSoMotKhiKhongKiemDuocO_Do()
    {
        // Thạch anh (-12, 25g) không đạt ngưỡng "giá trị cao" nên không được miễn hệ số 0,15 chỉ vì là khoáng sản;
        // nhưng ở trong nhà thì loại đồ này không kiếm được, hệ số cũng về 1.
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "FarmHouse");
        var q = Stack("(O)80", "Quartz", 10, 25, -12);
        r.Frame(Step, LocationKind.Indoors, "FarmHouse", q);
        r.Idle(Step + 300, LocationKind.Indoors, "FarmHouse", q);
        var f = Assert.Single(r.Findings);
        Assert.Equal(10 * 25 / 500.0, f.Points, 3);
    }

    [Fact]
    public void GoTrongNha_KhongDuocHanMuc_NgoaiTroiThiDuoc()
    {
        var wood = Stack("(O)388", "Wood", 100, 2, -16);

        var inside = new Run();
        inside.Frame(0, LocationKind.Indoors, "FarmHouse");
        inside.Frame(Step, LocationKind.Indoors, "FarmHouse", wood);
        inside.Idle(Step + 300, LocationKind.Indoors, "FarmHouse", wood);
        var f = Assert.Single(inside.Findings);
        Assert.Contains("+100", f.Summary);

        var outside = new Run();
        outside.Frame(0, LocationKind.Outdoors, "Farm");
        outside.Frame(Step, LocationKind.Outdoors, "Farm", Stack("(O)388", "Wood", 30, 2, -16));
        outside.Idle(Step + 300, LocationKind.Outdoors, "Farm", Stack("(O)388", "Wood", 30, 2, -16));
        Assert.Empty(outside.Findings);
    }

    [Fact]
    public void NongSan_ThuHoachTrongNha_VanDuocHanMuc()
    {
        // Chậu cây trong nhà, nhà kính: nông sản kiếm được ở mọi nơi.
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "FarmHouse");
        var parsnip = Stack("(O)24", "Parsnip", 10, 35, -75);
        r.Frame(Step, LocationKind.Indoors, "FarmHouse", parsnip);
        r.Idle(Step + 300, LocationKind.Indoors, "FarmHouse", parsnip);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void TatTuyChon_HanMucApMoiNoi_NhuBanCu()
    {
        var r = new Run(new GuardOptions { GatherAllowanceByLocation = false });
        r.Frame(0, LocationKind.Indoors, "FarmHouse");
        r.Frame(Step, LocationKind.Indoors, "FarmHouse", Diamonds(2));   // 1.500g: hạn mức nuốt 2 viên
        r.Idle(Step + 300, LocationKind.Indoors, "FarmHouse", Diamonds(2));
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void KhongBietDiaDiem_GiuHanhViCu()
    {
        var r = new Run();
        r.Frame(0, LocationKind.Unknown, "???");
        r.Frame(Step, LocationKind.Unknown, "???", Stack("(O)388", "Wood", 30, 2, -16));
        r.Idle(Step + 300, LocationKind.Unknown, "???", Stack("(O)388", "Wood", 30, 2, -16));
        Assert.Empty(r.Findings);
    }

    // ---------- Geode ----------

    private static ItemStack Geodes(int n) => Stack("(O)535", "Geode", n, 50, 0, geode: true);

    [Fact]
    public void DapGeodeODeClint_TrongNha_RaKhoangSan_KhongBiBat()
    {
        var dolomite = Stack("(O)543", "Dolomite", 1, 300, -12);
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", Geodes(5));
        r.Frame(Step, LocationKind.Indoors, "Blacksmith", Geodes(4));              // đưa Clint 1 geode
        r.Frame(2 * Step, LocationKind.Indoors, "Blacksmith", Geodes(4), dolomite); // lấy khoáng sản ra
        r.Idle(2 * Step + 400, LocationKind.Indoors, "Blacksmith", Geodes(4), dolomite);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void DapGeodeOmni_RaManhNguSac_KhongBiBat()
    {
        var omni = Stack("(O)749", "Omni Geode", 3, 0, 0, geode: true);
        var prismatic = Stack("(O)74", "Prismatic Shard", 1, 2000, -2);
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", omni);
        r.Frame(Step, LocationKind.Indoors, "Blacksmith", Stack("(O)749", "Omni Geode", 2, 0, 0, geode: true));
        r.Frame(2 * Step, LocationKind.Indoors, "Blacksmith", Stack("(O)749", "Omni Geode", 2, 0, 0, geode: true), prismatic);
        r.Idle(2 * Step + 400, LocationKind.Indoors, "Blacksmith", Stack("(O)749", "Omni Geode", 2, 0, 0, geode: true), prismatic);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void DapGeodeRaDa_NhieuVien_KhongBiBat()
    {
        var stone = Stack("(O)390", "Stone", 20, 2, -16);
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", Geodes(1));
        r.Frame(Step, LocationKind.Indoors, "Blacksmith");
        r.Frame(2 * Step, LocationKind.Indoors, "Blacksmith", stone);
        r.Idle(2 * Step + 400, LocationKind.Indoors, "Blacksmith", stone);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void MotGeode_ChiBaoChoGioiHanGiaTri_PhanVuotBiBat()
    {
        // 1 geode cho phép tối đa 2.000g: 2 Kim cương (1.500g) được, 3 viên còn lại bị tính.
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", Geodes(1));
        r.Frame(Step, LocationKind.Indoors, "Blacksmith");
        r.Frame(2 * Step, LocationKind.Indoors, "Blacksmith", Diamonds(5));
        r.Idle(2 * Step + 400, LocationKind.Indoors, "Blacksmith", Diamonds(5));

        var f = Assert.Single(r.Findings);
        Assert.Contains("+3", f.Summary);
    }

    [Fact]
    public void KhoangSanKhongCoGeodeMat_TrongNha_BiBat()
    {
        var dolomite = Stack("(O)543", "Dolomite", 1, 300, -12);
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", Geodes(5));
        r.Frame(Step, LocationKind.Indoors, "Blacksmith", Geodes(5), dolomite);     // geode không mất
        r.Idle(Step + 400, LocationKind.Indoors, "Blacksmith", Geodes(5), dolomite);
        Assert.Single(r.Findings);
    }

    [Fact]
    public void NguonGeodeHetHan_KhongCuuDuocKhoanTangSau()
    {
        var dolomite = Stack("(O)543", "Dolomite", 1, 300, -12);
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", Geodes(1));
        r.Frame(Step, LocationKind.Indoors, "Blacksmith");
        r.Idle(4000, LocationKind.Indoors, "Blacksmith");                            // quá GeodeCreditTtlTicks (3.600)
        r.Frame(4030, LocationKind.Indoors, "Blacksmith", dolomite);
        r.Idle(4030 + 300, LocationKind.Indoors, "Blacksmith", dolomite);
        Assert.Single(r.Findings);
    }

    [Fact]
    public void GeodeNguonDenSauKhiGainDoTre_VanGhepDuoc()
    {
        // Món ra xuất hiện trước khi geode biến mất trong ảnh chụp (trễ mạng): vẫn trong hạn chờ nên ghép được.
        var dolomite = Stack("(O)543", "Dolomite", 1, 300, -12);
        var r = new Run();
        r.Frame(0, LocationKind.Indoors, "Blacksmith", Geodes(2));
        r.Frame(Step, LocationKind.Indoors, "Blacksmith", Geodes(2), dolomite);
        r.Frame(2 * Step, LocationKind.Indoors, "Blacksmith", Geodes(1), dolomite);
        r.Idle(2 * Step + 400, LocationKind.Indoors, "Blacksmith", Geodes(1), dolomite);
        Assert.Empty(r.Findings);
    }
}

/// <summary>Đầu ra của máy chế biến (Crystalarium, Keg...) là nguồn hợp lệ, kể cả trong nhà (Shed).</summary>
public class MachineOutputTests
{
    private const long Nhi = 3;
    private const int Step = 30;
    private const string Shed = "Shed";

    private static ItemStack Diamonds(int n) =>
        new() { Id = "(O)72", Name = "Diamond", Count = n, TotalValue = 750L * n, Category = -2 };

    private static PlayerSample Sample(long tick, params ItemStack[] items) => new()
    {
        FarmerId = Nhi, Name = "nhi", Tick = tick, GameDay = 7, TimeOfDay = 1000, Money = 500,
        Location = Shed, LocationKind = LocationKind.Indoors,
        Items = items.Where(i => i.Count > 0).ToDictionary(i => i.Id),
    };

    private static WorldSample Machines(params (string id, int n)[] ready)
    {
        var w = new WorldSample();
        var li = new LocationItems();
        foreach (var (id, n) in ready) li.Machines[id] = n;
        w.Locations[Shed] = li;
        return w;
    }

    private static List<Finding> Play(GuardEngine e, params (long tick, WorldSample world, ItemStack[] items)[] frames)
    {
        var all = new List<Finding>();
        long last = 0;
        ItemStack[] lastItems = System.Array.Empty<ItemStack>();
        WorldSample lastWorld = new();
        foreach (var (tick, world, items) in frames)
        {
            e.BeginRound(world, tick);
            all.AddRange(e.Observe(Sample(tick, items)).Findings);
            (last, lastItems, lastWorld) = (tick, items, world);
        }
        for (int i = 1; i <= 12; i++)   // chụp thêm cho các khoản quá hạn chờ
        {
            long t = last + i * Step;
            e.BeginRound(lastWorld, t);
            all.AddRange(e.Observe(Sample(t, lastItems)).Findings);
        }
        return all;
    }

    [Fact]
    public void CrystalariumTrongShed_LayKimCuong_KhongBiBat()
    {
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, Machines(("(O)72", 1)), new ItemStack[0]),
            (Step, Machines(), new[] { Diamonds(1) }));       // máy hết đồ chờ lấy, túi +1 Kim cương
        Assert.Empty(f);
    }

    [Fact]
    public void DayCrystalarium_LayCungLuc_KhongBiBat()
    {
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, Machines(("(O)72", 6)), new ItemStack[0]),
            (Step, Machines(), new[] { Diamonds(6) }));
        Assert.Empty(f);
    }

    [Fact]
    public void LayMayMucTre_TuiTangTruocKhiMayTrong_VanGhepDuoc()
    {
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, Machines(("(O)72", 1)), new ItemStack[0]),
            (Step, Machines(("(O)72", 1)), new[] { Diamonds(1) }),   // túi tăng trước (trễ mạng)
            (2 * Step, Machines(), new[] { Diamonds(1) }));
        Assert.Empty(f);
    }

    [Fact]
    public void PlayerAddKimCuongTrongShed_VanBiBat()
    {
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, Machines(), new ItemStack[0]),
            (Step, Machines(), new[] { Diamonds(5) }));
        var finding = Assert.Single(f);
        Assert.Contains("+5", finding.Summary);
    }

    [Fact]
    public void MayCoSanSangNhungKhongAiLay_PlayerAddVanBiBat()
    {
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, Machines(("(O)72", 3)), new ItemStack[0]),
            (Step, Machines(("(O)72", 3)), new[] { Diamonds(5) }));   // máy vẫn đầy: không có nguồn
        Assert.Single(f);
    }

    [Fact]
    public void LayMotVienTuMay_ThemNamVienNua_PhanVuotBiBat()
    {
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, Machines(("(O)72", 1)), new ItemStack[0]),
            (Step, Machines(), new[] { Diamonds(6) }));
        var finding = Assert.Single(f);
        Assert.Contains("+5", finding.Summary);
    }

    [Fact]
    public void MayOMotDiaDiemKhac_KhongCuuDuocNguoiDungOShed()
    {
        var other = new WorldSample();
        other.Locations["Barn"] = new LocationItems { Machines = { ["(O)72"] = 1 } };
        var empty = new WorldSample();
        empty.Locations["Barn"] = new LocationItems();
        var f = Play(new GuardEngine(new GuardOptions()),
            (0, other, new ItemStack[0]),
            (Step, empty, new[] { Diamonds(1) }));
        Assert.Single(f);
    }
}
