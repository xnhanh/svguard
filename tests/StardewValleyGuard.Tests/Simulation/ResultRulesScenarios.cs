using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Máy chạy nhanh, túi đồ, tình cảm vật nuôi, xây nhanh, nâng nhà: kết quả không qua đường hợp lệ của game.</summary>
public class ResultRulesScenarios
{
    private static (Sim s, SimFarmer a) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions { EnableFastMachineRule = true, EnableAnimalFriendshipRule = true });
        var a = s.Join(3, "nhi"); s.Seconds(5);
        return (s, a);
    }

    private static MachineState Keg(int minutes, long owner = 3, string output = "(O)348") => new("Farm", 10, 10, "Keg", output, minutes, owner);

    // ---------------- Máy ----------------

    [Fact]
    public void MayChayDungGio_KhongBiBat()
    {
        var (s, a) = Start();
        s.Machines.Add(Keg(300)); s.Seconds(1);
        for (int i = 0; i < 12; i++)
        {
            s.TimeOfDay += 10; if (s.TimeOfDay % 100 >= 60) s.TimeOfDay += 40;
            s.Machines[0] = Keg(300 - 10 * (i + 1)); s.Seconds(2);
        }
        Assert.Empty(s.For(a, "may-nhanh"));
    }

    [Fact]
    public void MayLamXongNgayLapTuc_BiBat()
    {
        var (s, a) = Start();
        s.Machines.Add(Keg(300)); s.Seconds(2);
        s.Machines[0] = Keg(0 + 1); s.Seconds(3);   // giờ game không đổi mà máy gần xong
        Assert.NotEmpty(s.For(a, "may-nhanh"));
    }

    [Fact]
    public void MayGiamNhanhNhungGioGameDuoiKip_KhongBiBat()
    {
        var (s, a) = Start();
        s.Machines.Add(Keg(300)); s.Seconds(2);
        s.Machines[0] = Keg(100);                    // sự kiện đẩy giờ: máy giảm trước, đồng hồ cập nhật sau
        s.Seconds(0.5);
        s.TimeOfDay = 1320;                          // 200 phút sau, đồng hồ đã đuổi kịp
        s.Seconds(3);
        Assert.Empty(s.For(a, "may-nhanh"));
    }

    [Fact]
    public void MayDuocNapLai_HoacDoiNguyenLieu_KhongBiBat()
    {
        var (s, a) = Start();
        s.Machines.Add(Keg(300)); s.Seconds(2);
        s.Machines[0] = Keg(50, output: "(O)350"); s.Seconds(3);   // thay nguyên liệu: đầu ra khác
        s.Machines[0] = Keg(400, output: "(O)350"); s.Seconds(3);  // nạp lại
        Assert.Empty(s.For(a, "may-nhanh"));
    }

    [Fact]
    public void MayCuaHostHayNguoiKhongTheoDoi_KhongQuyChoAi()
    {
        var (s, a) = Start();
        s.Machines.Add(Keg(300, owner: 999)); s.Seconds(2);
        s.Machines[0] = Keg(1, owner: 999); s.Seconds(3);
        Assert.Empty(s.For(a, "may-nhanh"));
    }

    [Fact]
    public void QuaNgayMoi_MayGiamNhieu_KhongBiBat()
    {
        var (s, a) = Start();
        s.Machines.Add(Keg(300)); s.Seconds(2);
        s.Day++; s.TimeOfDay = 600; s.Machines[0] = Keg(0 + 1); s.Seconds(3);
        Assert.Empty(s.For(a, "may-nhanh"));
    }

    [Fact]
    public void TatLuatMay_KhongBat()
    {
        var (s, a) = Start(new GuardOptions { EnableFastMachineRule = false, EnableAnimalFriendshipRule = true });
        s.Machines.Add(Keg(300)); s.Seconds(2); s.Machines[0] = Keg(1); s.Seconds(3);
        Assert.Empty(s.For(a, "may-nhanh"));
    }

    // ---------------- Vật nuôi ----------------

    private static AnimalState Cow(int friendship, long owner = 3) => new(77, "Barn", "Bessie", friendship, owner);

    [Fact]
    public void VuotVeThongThuong_KhongBiBat()
    {
        var (s, a) = Start();
        s.Animals.Add(Cow(100)); s.Seconds(2);
        s.Animals[0] = Cow(130); s.Seconds(2);        // vuốt 15 + nghề 15
        s.Animals[0] = Cow(146); s.Seconds(2);        // cho ăn 16
        Assert.Empty(s.For(a, "vat-nuoi"));
    }

    [Fact]
    public void TinhCamNhayVot_BiBat()
    {
        var (s, a) = Start();
        s.Animals.Add(Cow(100)); s.Seconds(2);
        s.Animals[0] = Cow(1000); s.Seconds(2);
        Assert.Single(s.For(a, "vat-nuoi"));
    }

    [Fact]
    public void TinhCamNhayVot_QuaNgayMoi_KhongBiBat()
    {
        var (s, a) = Start();
        s.Animals.Add(Cow(100)); s.Seconds(2);
        s.Day++; s.Animals[0] = Cow(1000); s.Seconds(2);
        Assert.Empty(s.For(a, "vat-nuoi"));
    }

    // ---------------- Công trình ----------------

    private static BuildingState Barn(int build, int up = 0, bool magical = false, long owner = 3) => new("Farm", 20, 20, "Barn", build, up, owner, magical);

    [Fact]
    public void XayXongNhanhGiuaNgay_BiBat()
    {
        var (s, a) = Start();
        s.Buildings.Add(Barn(2)); s.Seconds(2);
        s.Buildings[0] = Barn(0); s.Seconds(2);
        Assert.Single(s.For(a, "xay-nhanh"));
    }

    [Fact]
    public void NangCapNhanh_BiBat_ConQuaDem_KhongBiBat()
    {
        var (s, a) = Start();
        s.Buildings.Add(Barn(0, up: 2)); s.Seconds(2);
        s.Buildings[0] = Barn(0, up: 0); s.Seconds(2);
        Assert.Single(s.For(a, "xay-nhanh"));
        s.Buildings[0] = Barn(2); s.Seconds(2);
        s.Day++; s.Buildings[0] = Barn(1); s.Seconds(2);
        Assert.Single(s.For(a, "xay-nhanh"));
    }

    [Fact]
    public void CongTrinhCuaWizard_KhongTinh()
    {
        var (s, a) = Start();
        s.Buildings.Add(Barn(2, magical: true)); s.Seconds(2);
        s.Buildings[0] = Barn(0, magical: true); s.Seconds(2);
        Assert.Empty(s.For(a, "xay-nhanh"));
    }

    // ---------------- Túi đồ ----------------

    [Fact]
    public void MuaTuiOPierre_KhongBiBat()
    {
        var (s, a) = Start();
        a.Money = 5000; s.Seconds(2);
        a.Money = 3000; a.MaxItems = 24; s.Seconds(2);
        a.Money = 20000; s.Seconds(2);
        a.Money = 10000; a.MaxItems = 36; s.Seconds(2);
        Assert.Empty(s.For(a, "tui-do"));
    }

    [Fact]
    public void TuiToRaKhongTraTien_BiBat()
    {
        var (s, a) = Start();
        a.MaxItems = 24; s.Seconds(2);
        Assert.Single(s.For(a, "tui-do"));
    }

    [Fact]
    public void TuiNhayThang36_BiBat_DuTraTien()
    {
        var (s, a) = Start();
        a.Money = 20000; s.Seconds(2);
        a.Money = 8000; a.MaxItems = 36; s.Seconds(2);   // 12 lên 36 một bước: Pierre không có
        Assert.Single(s.For(a, "tui-do"));
    }

    [Fact]
    public void TuiToRa_TienGiamItHon_BiBat()
    {
        var (s, a) = Start();
        a.Money = 5000; s.Seconds(2);
        a.Money = 4000; a.MaxItems = 24; s.Seconds(2);
        Assert.Single(s.For(a, "tui-do"));
    }

    // ---------------- Nâng nhà ----------------

    [Fact]
    public void NangNhaQuaRobin_KhongBiBat()
    {
        var (s, a) = Start();
        a.DaysUntilHouse = 3; s.Seconds(2);
        a.DaysUntilHouse = 1; s.Seconds(2);
        a.DaysUntilHouse = -1; a.HouseLevel = 1; s.Seconds(2);
        Assert.Empty(s.For(a, "nang-nha"));
    }

    [Fact]
    public void NhaLenCapKhongCoDon_BiBat()
    {
        var (s, a) = Start();
        a.HouseLevel = 2; s.Seconds(2);
        Assert.Single(s.For(a, "nang-nha"));
    }

    [Fact]
    public void NangNhaLanHai_PhaiCoDonMoi()
    {
        var (s, a) = Start();
        a.DaysUntilHouse = 2; s.Seconds(2);
        a.DaysUntilHouse = -1; a.HouseLevel = 1; s.Seconds(2);
        a.HouseLevel = 2; s.Seconds(2);
        Assert.Single(s.For(a, "nang-nha"));
    }

    [Fact]
    public void KhongDocDuocField_KhongBao()
    {
        var (s, a) = Start();
        a.MaxItems = -1; a.HouseLevel = -1; s.Seconds(2);
        a.MaxItems = 36; a.HouseLevel = 3; s.Seconds(2);
        Assert.Empty(s.For(a, "tui-do")); Assert.Empty(s.For(a, "nang-nha"));
    }

    [Fact]
    public void PhatTienMacDinhBang0_VaTuyChinhDuocChoCaNamLuat()
    {
        var o = new GuardOptions();
        foreach (var r in new[] { "may-nhanh", "tui-do", "vat-nuoi", "xay-nhanh", "nang-nha" }) Assert.Equal(0, new GuardEngine(o).FineGoldFor(r));
        var o2 = new GuardOptions { FineGoldMachine = 10, FineGoldBackpack = 20, FineGoldAnimal = 30, FineGoldBuild = 40, FineGoldHouse = 50 };
        var e = new GuardEngine(o2);
        Assert.Equal(new[] { 10, 20, 30, 40, 50 }, new[] { "may-nhanh", "tui-do", "vat-nuoi", "xay-nhanh", "nang-nha" }.Select(e.FineGoldFor));
        var bad = new GuardOptions { FineGoldHouse = -5 }; bad.Normalize();
        Assert.Equal(0, bad.FineGoldHouse);
    }

    [Fact]
    public void NhomChoPhepMod_BaoGomLuatMoi()
    {
        var set = RuleGroups.Resolve(new[] { "may", "xay-dung", "tui-do", "vat-nuoi" });
        foreach (var r in new[] { "may-nhanh", "xay-nhanh", "nang-nha", "tui-do", "vat-nuoi" }) Assert.Contains(r, set);
    }

    // ---------------- Tính năng thử nghiệm ----------------

    [Fact]
    public void MacDinhCacLuatThuNghiemTat()
    {
        var o = new GuardOptions();
        Assert.False(o.EnableFastMachineRule); Assert.False(o.EnableAnimalFriendshipRule); Assert.False(o.EnableLuckAlertRule); Assert.False(o.ExperimentalCountsScore);
        Assert.False(o.EnableBackpackRule); Assert.False(o.EnableHouseUpgradeRule); Assert.False(o.EnableFastBuildRule);   // chưa thử trong game nên phát hành tắt
    }

    [Fact]
    public void LuatThuNghiem_ChiGhiNhatKy_KhongCongDiem_KhongPhat()
    {
        var (s, a) = Start(new GuardOptions { EnableAnimalFriendshipRule = true, EnableMovementFine = true, FineGoldAnimal = 500, MovementFineMinLevel = ScoreLevel.None });
        s.Animals.Add(Cow(100)); s.Seconds(2);
        double before = s.Score(a);
        s.Animals[0] = Cow(1000); s.Seconds(2);
        var f = Assert.Single(s.For(a, "vat-nuoi"));
        Assert.True(f.Experimental);
        Assert.Equal(before, s.Score(a));
        Assert.Empty(s.Engine.TakeFines());
        Assert.StartsWith("[Thử nghiệm", EventText.Describe(f).text);
    }

    [Fact]
    public void BatCoChoPhepTinhDiem_LuatThuNghiemCongDiem()
    {
        var (s, a) = Start(new GuardOptions { EnableAnimalFriendshipRule = true, ExperimentalCountsScore = true });
        s.Animals.Add(Cow(100)); s.Seconds(2);
        double before = s.Score(a);
        s.Animals[0] = Cow(1000); s.Seconds(2);
        Assert.True(s.Score(a) > before);
    }

    [Fact]
    public void LuatChacChan_VanCongDiem()
    {
        var (s, a) = Start();
        double before = s.Score(a);
        a.HouseLevel = 2; s.Seconds(2);
        Assert.True(s.Score(a) > before);
        Assert.False(s.For(a, "nang-nha").Single().Experimental);
    }

    [Fact]
    public void VanMayDoiGiuaNgay_BaoChungKhongQuyChoAi()
    {
        var (s, a) = Start(new GuardOptions { EnableLuckAlertRule = true });
        s.DailyLuck = 0.02; s.Seconds(2);
        s.DailyLuck = 0.1; s.Seconds(2);
        var alert = Assert.Single(s.Engine.TakeNotices());
        Assert.Contains("[Thử nghiệm]", alert.Text);
    }

    [Fact]
    public void VanMay_DoiLucSangNgay_HayCungTuong_KhongBao()
    {
        var (s, a) = Start(new GuardOptions { EnableLuckAlertRule = true });
        s.DailyLuck = 0.02; s.Seconds(2);
        s.DailyLuck = 0.12; s.Seconds(2);                 // cúng ở tượng
        s.Day++; s.TimeOfDay = 600; s.DailyLuck = -0.07; s.Seconds(2);   // sang ngày mới
        Assert.Empty(s.Engine.TakeNotices());
    }

    [Fact]
    public void VanMayTatMacDinh_KhongBao()
    {
        var (s, a) = Start();
        s.DailyLuck = 0.02; s.Seconds(2); s.DailyLuck = 0.1; s.Seconds(2);
        Assert.Empty(s.Engine.TakeNotices());
    }
}

public class WorldFixScenarios
{
    private static GuardOptions On(bool machine = false, bool animal = false) => new()
    {
        EnableFastMachineRule = true, EnableAnimalFriendshipRule = true, ReactFastMachine = machine, ReactAnimalFriendship = animal,
    };

    private static (Sim s, SimFarmer a) Start(GuardOptions o)
    {
        var s = new Sim(o); var a = s.Join(3, "nhi"); s.Seconds(5); return (s, a);
    }

    private static MachineState Keg(int minutes) => new("Farm", 10, 10, "Keg", "(O)348", minutes, 3);
    private static AnimalState Cow(int f) => new(77, "Barn", "Bessie", f, 3);

    [Fact]
    public void MacDinhTat_KhongSuaGiCa()
    {
        var (s, a) = Start(On());
        s.Machines.Add(Keg(300)); s.Seconds(2); s.Machines[0] = Keg(1); s.Seconds(3);
        s.Animals.Add(Cow(100)); s.Seconds(2); s.Animals[0] = Cow(1000); s.Seconds(3);
        Assert.Empty(s.WorldFixed);
        Assert.Equal(1, s.Machines[0].Minutes); Assert.Equal(1000, s.Animals[0].Friendship);
    }

    [Fact]
    public void BatTuyChon_MayDuocDatLaiVeMucDuKien()
    {
        var (s, a) = Start(On(machine: true));
        s.Machines.Add(Keg(300)); s.Seconds(2);
        s.Machines[0] = Keg(0 + 1); s.Seconds(3);
        Assert.Equal((3L, "machine", 1), s.WorldFixed.Single());
        Assert.InRange(s.Machines[0].Minutes, 280, 310);                      // về gần 300 (đồng hồ game gần như không trôi)
    }

    [Fact]
    public void BatTuyChon_TinhCamVatNuoiVeMucCu()
    {
        var (s, a) = Start(On(animal: true));
        s.Animals.Add(Cow(100)); s.Seconds(2);
        s.Animals[0] = Cow(1000); s.Seconds(2);
        Assert.Equal(100, s.Animals[0].Friendship);
        Assert.Single(s.WorldFixed);
    }

    [Fact]
    public void CheatApLaiMoiLan_DungSauMotSoLan_VaCoThongBao()
    {
        var (s, a) = Start(On(animal: true)); s.WorldOverwrites = true;
        s.Animals.Add(Cow(100)); s.Seconds(2);
        s.Animals[0] = Cow(1000);
        s.Seconds(30);
        Assert.True(s.Engine.IsWorldFixBlocked(a.Id, "animal"));
        Assert.True(s.WorldFixed.Count <= 4, $"sửa {s.WorldFixed.Count} lần");
        Assert.Contains(s.Engine.TakeNotices(), n => n.Text.Contains("ghi đè"));
    }

    [Fact]
    public void QuaNgayMoi_HetChan()
    {
        var (s, a) = Start(On(animal: true)); s.WorldOverwrites = true;
        s.Animals.Add(Cow(100)); s.Seconds(2); s.Animals[0] = Cow(1000); s.Seconds(30);
        Assert.True(s.Engine.IsWorldFixBlocked(a.Id, "animal"));
        s.Day++; s.TimeOfDay = 600; s.Seconds(2);
        Assert.False(s.Engine.IsWorldFixBlocked(a.Id, "animal"));
    }

    [Fact]
    public void TinhCamTangBinhThuong_KhongBiSua()
    {
        var (s, a) = Start(On(animal: true));
        s.Animals.Add(Cow(100)); s.Seconds(2); s.Animals[0] = Cow(130); s.Seconds(3);
        Assert.Empty(s.WorldFixed); Assert.Equal(130, s.Animals[0].Friendship);
    }
}
