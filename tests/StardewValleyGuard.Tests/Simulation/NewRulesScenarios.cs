using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Năng lượng vô hạn, thân thiết NPC tăng vọt và cây lớn giữa ngày. Máu không đồng bộ nên không có kịch bản.</summary>
public class NewRulesScenarios
{
    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    // ---------- Năng lượng ----------

    [Fact]
    public void NangLuongDayKhiDungCongCuLienTuc_BiBat()
    {
        var (s, f) = Start();
        f.Stamina = 270; f.UsingStaminaTool = true;
        s.Seconds(10);
        var found = s.For(f, "nang-luong");
        Assert.NotEmpty(found);
        Assert.Contains("năng lượng không giảm", found[0].Summary);
    }

    [Fact]
    public void DungCongCuBinhThuong_NangLuongTut_KhongBiBat()
    {
        var (s, f) = Start();
        f.UsingStaminaTool = true;
        for (int i = 0; i < 60; i++) { f.Stamina = 270 - (i + 1) * 1.5f; s.Seconds(1); }   // mỗi lần dùng tụt năng lượng
        Assert.Empty(s.For(f, "nang-luong"));
    }

    [Fact]
    public void DungMotHaiLanDauKhiDay_ChuaNangLuongTut_KhongBiBat()
    {
        var (s, f) = Start();
        f.Stamina = 270; f.UsingStaminaTool = true;
        s.Seconds(3);                                             // 1 đến 2 lần chụp trước khi lần vung đầu trừ năng lượng
        f.Stamina = 268;
        s.Seconds(60);
        Assert.Empty(s.For(f, "nang-luong"));
    }

    [Fact]
    public void KhongDungCongCuTonNangLuong_NangLuongDay_KhongBiBat()
    {
        var (s, f) = Start();
        f.Stamina = 270; f.UsingStaminaTool = false;               // đứng chơi, câu cá, dùng kiếm, công cụ Hiệu quả, buff Tượng Phước Lành: lớp mod đã loại
        s.Seconds(120);
        Assert.Empty(s.For(f, "nang-luong"));
    }

    [Fact]
    public void KhongDocDuocNangLuong_BoQua()
    {
        var (s, f) = Start();
        f.UsingStaminaTool = true;
        s.Seconds(60);
        Assert.Empty(s.For(f, "nang-luong"));
    }

    [Fact]
    public void TatLuatNangLuong_ThiKhongKiemTra()
    {
        var (s, f) = Start(new GuardOptions { EnableEnergyRule = false });
        f.Stamina = 270; f.UsingStaminaTool = true;
        s.Seconds(60);
        Assert.Empty(s.For(f, "nang-luong"));
    }

    // ---------- Thân thiết NPC ----------

    private static Dictionary<string, int> Friends(int abigail = 0, int sam = 0, int leah = 0, int penny = 0) =>
        new() { ["Abigail"] = abigail, ["Sam"] = sam, ["Leah"] = leah, ["Penny"] = penny };

    [Fact]
    public void DatTimMotNpcLen10Tim_BiBat()
    {
        var (s, f) = Start();
        f.Friendship = Friends(abigail: 500); s.Seconds(3);
        f.Friendship = Friends(abigail: 2500); s.Seconds(3);        // +2000 (8 tim) trong một khoảng chụp
        var found = s.For(f, "than-thiet");
        Assert.Single(found);
        Assert.Contains("Abigail", found[0].Summary);
    }

    [Fact]
    public void QuaSinhNhatDuocYeuThich_Toi960Diem_KhongBiBat()
    {
        var (s, f) = Start();
        f.Friendship = Friends(sam: 400); s.Seconds(3);
        f.Friendship = Friends(sam: 400 + 960); s.Seconds(3);
        Assert.Empty(s.For(f, "than-thiet"));
    }

    [Fact]
    public void TroChuyenVaQuaMoiNgay_TangDanTheoNgay_KhongBiBat()
    {
        var (s, f) = Start();
        f.Friendship = Friends(abigail: 0); s.Seconds(3);
        for (int day = 0; day < 20; day++)
        {
            f.Friendship = Friends(abigail: f.Friendship!["Abigail"] + 20); s.Seconds(3);    // nói chuyện
            f.Friendship = Friends(abigail: f.Friendship!["Abigail"] + 80); s.Seconds(3);    // quà
            s.NextDay();
        }
        Assert.Empty(s.For(f, "than-thiet"));
    }

    [Fact]
    public void NhieuNpcCungTangHonMotTim_BiBat_DatTimHangLoat()
    {
        var (s, f) = Start();
        f.Friendship = Friends(); s.Seconds(3);
        f.Friendship = Friends(abigail: 300, sam: 300, leah: 300, penny: 300); s.Seconds(3);
        var found = s.For(f, "than-thiet");
        Assert.Single(found);
        Assert.Contains("4 NPC", found[0].Summary);
    }

    [Fact]
    public void MotSuKienTangHaiNpcVua_KhongBiBat()
    {
        var (s, f) = Start();
        f.Friendship = Friends(); s.Seconds(3);
        f.Friendship = Friends(abigail: 250, sam: 250); s.Seconds(3);
        Assert.Empty(s.For(f, "than-thiet"));
    }

    [Fact]
    public void TangNhieuLanNhoTrongMotNgay_VuotTranNgay_BiBat()
    {
        var (s, f) = Start();
        f.Friendship = Friends(); s.Seconds(3);
        for (int i = 1; i <= 8; i++) { f.Friendship = Friends(abigail: i * 300); s.Seconds(3); }   // mỗi lần dưới ngưỡng nhưng tổng 2400 trong một ngày
        Assert.Single(s.For(f, "than-thiet"));
    }

    [Fact]
    public void LanChupDau_LamMoc_KhongTinhLaTang()
    {
        var (s, f) = Start();
        f.Friendship = Friends(abigail: 2500, sam: 1750);          // người chơi vào ván đã có sẵn tim
        s.Seconds(30);
        Assert.Empty(s.For(f, "than-thiet"));
    }

    // ---------- Cây lớn giữa ngày ----------

    private static CropState Crop(int x, int y, int phase, int day, bool full = false, string seed = "24") => new(x, y, seed, phase, day, full, false);

    [Fact]
    public void CayLonGiuaNgay_NguoiDungMotMinh_BiBat()
    {
        var (s, f) = Start();
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 0), Crop(11, 10, 1, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 4, 0), Crop(11, 10, 4, 0) };
        s.Seconds(3);
        var found = s.For(f, "cay-lon-nhanh");
        Assert.Single(found);
        Assert.Equal(6, found[0].Points);
    }

    [Fact]
    public void CayLonLucQuaNgay_KhongBiBat()
    {
        var (s, f) = Start();
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 3) };
        s.Seconds(3);
        s.NextDay();                                               // qua ngày: cây lớn hợp lệ
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 2, 0) };
        s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh"));
    }

    [Fact]
    public void ThuHoachCayMocLai_DatLaiNgayGiaiDoan_KhongBiBat()
    {
        var (s, f) = Start();
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 5, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 5, 4, full: true) };   // thu hoạch cây mọc lại: fullyGrown, đếm ngược 4 ngày
        s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh"));
    }

    [Fact]
    public void TrongCayMoi_VaThuHoachRoiTrongLai_KhongBiBat()
    {
        var (s, f) = Start();
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 5, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 0, 0, seed: "27") };   // thu hoạch xong, trồng loại khác ngay chỗ đó
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 0, 0, seed: "27"), Crop(12, 10, 0, 0) };
        s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh"));
    }

    [Fact]
    public void CoHostDungCungDiaDiem_KhongQuyLoi_ChiCanhBao()
    {
        var (s, f) = Start();
        s.HostAt.Add("Farm");
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 4, 0) };
        s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh"));
        var alert = Assert.Single(s.Engine.TakeCropAlerts());
        Assert.Equal("Farm", alert.Location);
    }

    [Fact]
    public void HaiFarmhandCungDiaDiem_KhongQuyLoi_ChiCanhBao()
    {
        var (s, f) = Start();
        var g = s.Join(4, "sam"); s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 4, 0) };
        s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh")); Assert.Empty(s.For(g, "cay-lon-nhanh"));
        Assert.Single(s.Engine.TakeCropAlerts());
    }

    [Fact]
    public void TatLuatCay_ThiKhongKiemTra()
    {
        var (s, f) = Start(new GuardOptions { EnableCropGrowthRule = false });
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 4, 0) };
        s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh"));
    }

    [Fact]
    public void CayTangNgayTrongGiaiDoan_BiBat()
    {
        var (s, f) = Start();
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 0) };
        s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(10, 10, 1, 2) };   // cùng giai đoạn nhưng số ngày đã đi tăng giữa ngày
        s.Seconds(3);
        Assert.Single(s.For(f, "cay-lon-nhanh"));
    }

    // ---------- Phạt tiền ----------

    private static void CropCheatBurst(Sim s, int times)
    {
        for (int i = 0; i < times; i++)
        {
            s.Crops["Farm"] = new List<CropState> { Crop(10, 10, i % 3, 0) };
            s.Seconds(3);
            s.Crops["Farm"] = new List<CropState> { Crop(10, 10, i % 3 + 1, 0) };
            s.Seconds(40);
        }
    }

    [Fact]
    public void PhatTienCayLon_ChiKhiBatCaHaiTuyChon()
    {
        var o = new GuardOptions { EnableMovementFine = true, MovementFineMinLevel = ScoreLevel.Low, MovementFineCooldownSeconds = 0 };
        var (s, f) = Start(o);
        CropCheatBurst(s, 3);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));                    // bật phạt chung nhưng chưa bật phạt luật cây

        var o2 = new GuardOptions { EnableMovementFine = true, FineGoldCrop = 500, MovementFineMinLevel = ScoreLevel.Low, MovementFineCooldownSeconds = 0 };
        var (s2, f2) = Start(o2);
        CropCheatBurst(s2, 3);
        Assert.True(s2.Engine.GetDebt(f2.Id) >= 500);
    }

    [Fact]
    public void PhatNangLuongVaThanThiet_MacDinhTat()
    {
        var o = new GuardOptions();
        Assert.False(o.EnableMovementFine); Assert.Equal(0, o.FineGoldEnergy); Assert.Equal(0, o.FineGoldFriendship);
        var o2 = new GuardOptions { EnableMovementFine = true, FineGoldEnergy = 500, MovementFineMinLevel = ScoreLevel.Low, MovementFineCooldownSeconds = 0 };
        var (s, f) = Start(o2);
        f.Stamina = 270; f.UsingStaminaTool = true;
        s.Seconds(20);
        Assert.True(s.Engine.GetDebt(f.Id) >= 500);
    }

    [Fact]
    public void CauHinhVoLy_ChuanHoa()
    {
        var o = new GuardOptions { EnergyStreak = 0, FriendshipJumpMax = -5, FriendshipManyNpcCount = 1 };
        Assert.True(o.Normalize());
        Assert.Equal(2, o.EnergyStreak); Assert.Equal(0, o.FriendshipJumpMax); Assert.Equal(2, o.FriendshipManyNpcCount);
    }
}
