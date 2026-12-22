using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>
/// Đối chứng cho LegitScenarios: cùng kịch bản nhưng thiếu nguồn hợp lệ thì phải bị bắt. Chứng minh các kịch bản chơi bình thường
/// thật sự đi qua logic ghép nguồn chứ không "sạch" vì lý do khác (hạn mức, ngưỡng...).
/// </summary>
public class ControlScenarios
{
    private static (Sim sim, SimFarmer nhi) Start()
    {
        var sim = new Sim();
        var nhi = sim.Join(3, "nhi");
        sim.Seconds(5);
        return (sim, nhi);
    }

    [Fact]
    public void CrystalariumKhongCoMay_KimCuongXuatHienTrongShed_BiBat()
    {
        var (s, f) = Start(); f.Place("Shed", LocationKind.Indoors); s.Frames(1);
        f.Add("(O)72", "Diamond", 6, 750, -2); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void GeodeKhongMat_KhoangSanXuatHienOTiemClint_BiBat()
    {
        var (s, f) = Start(); f.Place("Blacksmith", LocationKind.Indoors); s.Frames(1);
        f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void DonQiKhongCoNguon_DaQuyTangDungSo_BiBat()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        f.QiGems += 25; s.Settle();
        Assert.NotEmpty(s.For(f, "tao-da-quy-qi"));
    }

    [Fact]
    public void TienThuongDonKhongCoNguon_BiBat()
    {
        var (s, f) = Start(); f.Money += 5000; s.Settle();
        Assert.NotEmpty(s.For(f, "tao-tien"));
    }

    [Fact]
    public void ThungHangKhongKhai_TienVeNhungKhongCoDoRoiKhoiTui_BiBat()
    {
        var (s, f) = Start(); s.NextDay(); f.Money += 3500; s.Settle();
        Assert.NotEmpty(s.For(f, "tao-tien"));
    }

    [Fact]
    public void HaiHetNhaKinhNhungHostKhongThayCayChin_BiBatPhanVuotHanMuc()
    {
        var (s, f) = Start(); f.Place("Greenhouse", LocationKind.Greenhouse); s.Frames(1);
        for (int i = 0; i < 100; i++) { f.Add("(O)454", "Ancient Fruit", 1, 550, -79); s.Frames(1); }   // không có cây chín nào trong thế giới
        s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void MayOMotDiaDiemKhac_KhongCuuDuocNguoiDungOShed()
    {
        var (s, f) = Start(); f.Place("Shed", LocationKind.Indoors); s.Frames(1);
        s.Loc("Barn").Machines["(O)72"] = 6;                            // máy ở nơi không ai đứng: host không chụp
        f.Add("(O)72", "Diamond", 6, 750, -2); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void OcChoVang_ThemMoiMotSoLonKhongCoDauVet_BiBao_ThemNhoDuoiMucChoPhep_KhongBao()
    {
        var (a, _) = Start(); a.WalnutFound += 10; a.WalnutBalance += 10; a.Settle();
        Assert.Empty(a.WalnutAlerts);                                    // giới hạn đã ghi trong docs: dưới khoảng 15 quả không bị báo
        var (b, _) = Start(); b.WalnutFound += 30; b.WalnutBalance += 30; b.Settle();
        Assert.Single(b.WalnutAlerts);
    }
}
