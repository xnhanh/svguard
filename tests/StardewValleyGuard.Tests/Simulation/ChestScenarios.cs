using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Đồ chuyển qua rương trên bản đồ host: đồ cheat cất vào rương được nhận ra, việc cất không thành nguồn hợp lệ, người lấy đồ hợp lệ không bị bắt nhầm.</summary>
public class ChestScenarios
{
    private const string Bar = "(O)337";

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions());
        var f = s.Join(3, "nhi");
        f.Place("Farm", LocationKind.Outdoors);
        s.Seconds(5);
        return (s, f);
    }

    /// <summary>Giống lớp mod: báo cho engine việc cất rương rồi mới tới lần chụp có đồ giảm.</summary>
    private static int Deposit(Sim s, SimFarmer f, string item, int count, double unit = 1000)
    {
        int tainted = s.Engine.NotifyChestDeposit(f.Id, item, count, s.Tick);
        f.Set(item, "Item", f.Count(item) - count, unit, -15);
        s.Loc(f.Location).Containers[item] = s.Loc(f.Location).Containers.GetValueOrDefault(item) + count;
        s.Frames(1);
        return tainted;
    }

    [Fact]
    public void DoCheatCatVaoRuong_DuocNhanRaDungSoMon()
    {
        var (s, f) = Start();
        f.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();                       // cheat 20 thỏi: bị báo không rõ nguồn
        Assert.NotEmpty(s.For(f, "tao-do"));
        Assert.Equal(20, s.Engine.TaintedCount(f.Id, Bar, s.Tick));
        Assert.Equal(20, Deposit(s, f, Bar, 20));
        Assert.Equal(0, s.Engine.TaintedCount(f.Id, Bar, s.Tick));                  // đã tính vào lần cất
    }

    [Fact]
    public void CatMotPhan_ChiTruPhanDinhCheat()
    {
        var (s, f) = Start();
        f.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();
        Assert.Equal(8, Deposit(s, f, Bar, 8));
        Assert.Equal(12, s.Engine.TaintedCount(f.Id, Bar, s.Tick));
        Assert.Equal(12, Deposit(s, f, Bar, 12));
    }

    [Fact]
    public void CatDoHopLe_KhongPhaiDoCheat()
    {
        var (s, f) = Start();
        f.Set(Bar, "Iridium Bar", 30, 1000, -15); s.Rebase(f);                       // có sẵn từ đầu ván: không bị báo
        Assert.Equal(0, Deposit(s, f, Bar, 30));
        Assert.Empty(s.For(f, "tao-do"));
    }

    [Fact]
    public void CatNhieuHonPhanDinhCheat_ChiTinhPhanCheat()
    {
        var (s, f) = Start();
        f.Set(Bar, "Iridium Bar", 10, 1000, -15); s.Rebase(f);                       // 10 thỏi hợp lệ
        f.Add(Bar, "Iridium Bar", 5, 1000, -15); s.Settle();                          // thêm 5 thỏi cheat
        Assert.Equal(5, Deposit(s, f, Bar, 15));
    }

    [Fact]
    public void DinhCheatHetHan_ThiKhongTinhNua()
    {
        var o = new GuardOptions { TaintTtlSeconds = 60 };
        var (s, f) = Start(o);
        f.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();
        s.Seconds(120);
        Assert.Equal(0, Deposit(s, f, Bar, 20));
    }

    [Fact]
    public void TatTheoDoiRuong_KhongNhanRa()
    {
        var o = new GuardOptions { EnableChestWatch = false };
        var (s, f) = Start(o);
        f.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();
        Assert.Equal(0, Deposit(s, f, Bar, 20));
    }

    [Fact]
    public void CatRuongKhongThanhTinDungBan_KhongRuaDuocTienCheat()
    {
        var (s, f) = Start();
        f.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();
        Deposit(s, f, Bar, 20);                                                     // cất 20 thỏi (20.000g giá trị)
        f.Money += 20_000; s.Settle();                                              // rồi tiền tăng đúng bằng: không phải bán
        Assert.NotEmpty(s.For(f, "tao-tien"));
    }

    [Fact]
    public void KhongBaoViecCat_ThiLanGiamDoVanTinhLaBan_LoHongCu()
    {
        var (s, f) = Start();
        f.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();
        f.Set(Bar, "Iridium Bar", 0, 1000, -15); s.Seconds(1);                      // đồ biến mất nhưng engine không biết là cất rương
        f.Money += 20_000; s.Settle();
        Assert.Empty(s.For(f, "tao-tien"));                                         // bị coi là bán hợp lệ: đây chính là lỗ hổng mà việc báo cất rương bịt lại
    }

    [Fact]
    public void NguoiKhacLayDoTuRuong_KhongBiBatNham()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam");
        a.Place("Farm", LocationKind.Outdoors); b.Place("Farm", LocationKind.Outdoors);
        s.Seconds(5);
        s.Loc("Farm").Containers[Bar] = 20; s.Seconds(5);                            // rương trên bản đồ host có 20 thỏi do người khác cất
        s.Loc("Farm").Containers.Remove(Bar); b.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();   // sam lấy hết
        Assert.Empty(s.For(b, "tao-do"));
    }

    [Fact]
    public void NguoiKhacLayDoCheatTuRuong_KhongBiTinhLaCheat_NhungNguoiCatVanBiTinhDiem()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam");
        a.Place("Farm", LocationKind.Outdoors); b.Place("Farm", LocationKind.Outdoors);
        s.Seconds(5);
        a.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();
        Assert.True(s.Score(a) > 0);
        Deposit(s, a, Bar, 20);
        s.Loc("Farm").Containers.Remove(Bar); b.Add(Bar, "Iridium Bar", 20, 1000, -15); s.Settle();   // sam nhặt: nguồn là rương
        Assert.Empty(s.For(b, "tao-do"));
        Assert.Equal(0, s.Score(b), 3);
    }

    [Fact]
    public void MacDinh_BatTheoDoiVaTatLayLai()
    {
        var o = new GuardOptions();
        Assert.True(o.EnableChestWatch); Assert.True(o.RevertTaintedChestItems); Assert.Equal(1800, o.TaintTtlSeconds);
    }
}
