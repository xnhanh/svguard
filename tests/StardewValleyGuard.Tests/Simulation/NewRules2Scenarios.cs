using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Tự tưới nước, nâng cấp công cụ, nghề không khớp, Iridium bất thường và hủy cây lớn giữa ngày.</summary>
public class NewRules2Scenarios
{
    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    // ---------- Nâng cấp công cụ ----------

    [Fact]
    public void CongCuCapCaoXuatHienKhongQuaClint_BiBat()
    {
        var (s, f) = Start();
        f.ToolIds = new() { "(T)Axe", "(T)Hoe", "(T)Pickaxe", "(T)WateringCan" }; s.Seconds(3);
        f.ToolIds = new() { "(T)IridiumAxe", "(T)Hoe", "(T)Pickaxe", "(T)WateringCan" }; s.Seconds(3);
        var found = s.For(f, "nang-cap-cong-cu");
        Assert.Single(found);
        Assert.Contains("Axe", found[0].Summary);
    }

    [Fact]
    public void ClintTraDungCongCu_KhongBiBat()
    {
        var (s, f) = Start();
        f.ToolIds = new() { "(T)Axe" }; s.Seconds(3);
        f.ToolIds = new(); f.PendingTool = "(T)CopperAxe"; s.Seconds(3);            // đưa cho Clint
        s.Seconds(120);
        f.PendingTool = ""; f.ToolIds = new() { "(T)CopperAxe" }; s.Seconds(3);      // Clint trả
        Assert.Empty(s.For(f, "nang-cap-cong-cu"));
    }

    [Fact]
    public void ClintTraNhungLayCapCaoHonDangChoNangCap_BiBat()
    {
        var (s, f) = Start();
        f.ToolIds = new() { "(T)Axe" }; s.Seconds(3);
        f.ToolIds = new(); f.PendingTool = "(T)CopperAxe"; s.Seconds(3);
        f.PendingTool = ""; f.ToolIds = new() { "(T)IridiumAxe" }; s.Seconds(3);      // nhảy cóc ba cấp
        Assert.Single(s.For(f, "nang-cap-cong-cu"));
    }

    [Fact]
    public void LanChupDau_CongCuDaNangCap_LamMoc()
    {
        var (s, f) = Start();
        f.ToolIds = new() { "(T)GoldPickaxe", "(T)SteelHoe" };
        s.Seconds(30);
        Assert.Empty(s.For(f, "nang-cap-cong-cu"));
    }

    [Fact]
    public void CanCauVaCongCuLa_KhongTinh()
    {
        var (s, f) = Start();
        f.ToolIds = new() { "(T)Axe" }; s.Seconds(3);
        f.ToolIds = new() { "(T)Axe", "(T)IridiumRod", "(T)Scythe", "(T)ModTool" }; s.Seconds(3);
        Assert.Empty(s.For(f, "nang-cap-cong-cu"));
    }

    [Fact]
    public void KhongDocDuocCongCu_BoQua()
    {
        var (s, f) = Start();
        s.Seconds(60);
        Assert.Empty(s.For(f, "nang-cap-cong-cu"));
    }

    // ---------- Nghề ----------

    [Fact]
    public void NgheCap5KhiKyNangMoi3_BiBat()
    {
        var (s, f) = Start();
        f.Levels[0] = 3; f.Professions = new() { 0 };
        s.Seconds(10);
        Assert.Single(s.For(f, "nghe-sai"));
    }

    [Fact]
    public void NgheCap10KhongCoNgheGoc_BiBat()
    {
        var (s, f) = Start();
        f.Levels[0] = 10; f.Professions = new() { 4 };                          // Artisan (cấp 10 của Tiller) mà không có Tiller
        s.Seconds(10);
        Assert.Single(s.For(f, "nghe-sai"));
    }

    [Fact]
    public void HaiNgheCungCap_BiBat()
    {
        var (s, f) = Start();
        f.Levels[3] = 5; f.Professions = new() { 18, 19 };                      // Miner và Geologist cùng cấp 5
        s.Seconds(10);
        Assert.NotEmpty(s.For(f, "nghe-sai"));
    }

    [Fact]
    public void NgheHopLe_KhongBiBat()
    {
        var (s, f) = Start();
        f.Levels[0] = 10; f.Levels[4] = 5; f.Professions = new() { 1, 4, 24 };   // Tiller, Artisan, Fighter
        s.Seconds(60);
        Assert.Empty(s.For(f, "nghe-sai"));
    }

    [Fact]
    public void LechDongBoThoang_KhongBiBat()
    {
        var (s, f) = Start();
        f.Levels[0] = 5; f.Professions = new() { 0 };
        s.Seconds(60);
        f.Levels[0] = 4;                                                         // một hai lần chụp lệch (cấp đồng bộ chậm)
        s.Seconds(2);
        f.Levels[0] = 5;
        s.Seconds(60);
        Assert.Empty(s.For(f, "nghe-sai"));
    }

    // ---------- Tự tưới nước ----------

    [Fact]
    public void CaRuongDuocTuoiMaKhongAiCamBinh_BiBat()
    {
        var (s, f) = Start();
        s.Watered["Farm"] = 0; s.Seconds(3);
        s.Watered["Farm"] = 60; s.Seconds(3);
        var found = s.For(f, "tuoi-nuoc");
        Assert.Single(found);
        Assert.Equal(6, found[0].Points);
    }

    [Fact]
    public void TuoiBangBinh_VaiO_KhongBiBat()
    {
        var (s, f) = Start();
        s.Watered["Farm"] = 0; s.Seconds(3);
        f.UsingWateringCan = true;
        for (int i = 1; i <= 12; i++) { s.Watered["Farm"] = i * 3; s.Seconds(1); }      // mỗi lần vung tưới thêm vài ô
        Assert.Empty(s.For(f, "tuoi-nuoc"));
    }

    [Fact]
    public void CoBinhNhungTuoiHonNamMuoiLamO_BiBat()
    {
        var (s, f) = Start();
        s.Watered["Farm"] = 0; s.Seconds(3);
        f.UsingWateringCan = true; s.Seconds(1);
        s.Watered["Farm"] = 80; s.Seconds(2);
        Assert.NotEmpty(s.For(f, "tuoi-nuoc"));
    }

    [Fact]
    public void MuaVoiPhunVaNgayMoi_KhongBiBat()
    {
        var (s, f) = Start();
        s.Watered["Farm"] = 0; s.Seconds(3);
        s.NextDay();                                                              // qua ngày: mưa, vòi phun, vợ chồng tưới cùng lúc
        s.Watered["Farm"] = 200; s.Seconds(3);
        Assert.Empty(s.For(f, "tuoi-nuoc"));
    }

    [Fact]
    public void CoHostCungDiaDiem_ChiCanhBao()
    {
        var (s, f) = Start();
        s.HostAt.Add("Farm");
        s.Watered["Farm"] = 0; s.Seconds(3);
        s.Watered["Farm"] = 60; s.Seconds(3);
        Assert.Empty(s.For(f, "tuoi-nuoc"));
        Assert.Contains("tưới", Assert.Single(s.Engine.TakeCropAlerts()).What);
    }

    [Fact]
    public void TuoiMotVaiOLeTe_KhongBiBat()
    {
        var (s, f) = Start();
        s.Watered["Farm"] = 0; s.Seconds(3);
        s.Watered["Farm"] = 3; s.Seconds(3);
        Assert.Empty(s.For(f, "tuoi-nuoc"));
    }

    // ---------- Iridium ----------

    [Fact]
    public void IridiumTangVotCungDoKhongRoNguon_BiBat()
    {
        var (s, f) = Start();
        f.Place("Farm", LocationKind.Outdoors);
        f.IridiumCount = 0; s.Seconds(2);
        f.Add("(O)337", "Iridium Bar", 20, 1000, -15); f.IridiumCount = 20; s.Seconds(40);
        Assert.NotEmpty(s.For(f, "tao-do"));
        Assert.Single(s.For(f, "iridium"));
    }

    [Fact]
    public void IridiumTangNhungCoNguonHopLe_KhongBiBat()
    {
        var (s, f) = Start();
        f.Place("Farm", LocationKind.Outdoors);
        s.Loc("Farm").Containers["(O)337"] = 20; s.Seconds(5);                       // rương có 40 món
        s.Loc("Farm").Containers.Clear(); f.Add("(O)337", "Iridium Bar", 20, 1000, -15); f.IridiumCount = 20; s.Seconds(40);   // lấy ra khỏi rương
        Assert.Empty(s.For(f, "iridium"));
    }

    [Fact]
    public void IridiumTangItNhungKhongRoNguon_KhongBiBatLuatIridium()
    {
        var (s, f) = Start();
        f.Place("Farm", LocationKind.Outdoors);
        f.Add("(O)24", "Parsnip", 40, 35, -75); f.IridiumCount = 3; s.Seconds(40);
        Assert.Empty(s.For(f, "iridium"));
    }

    // ---------- Hủy cây lớn giữa ngày ----------

    private static CropState Crop(int phase, int day = 0, string seed = "24") => new(10, 10, seed, phase, day, false, false);

    private static GuardOptions CropRevertOn() => new()
    {
        EnableStealthRevert = true, RevertCropGrowth = true, RevertMinLevel = ScoreLevel.Low, RevertDelayMinSeconds = 5, RevertDelayMaxSeconds = 10,
    };

    private static void Cheat(Sim s, int from, int to)
    {
        s.Crops["Farm"] = new List<CropState> { Crop(from) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(to) }; s.Seconds(3);
    }

    [Fact]
    public void HuyCayMacDinhTat_CayKhongBiDatLai()
    {
        var (s, f) = Start(new GuardOptions { EnableStealthRevert = true, RevertMinLevel = ScoreLevel.Low });
        Cheat(s, 1, 4); s.Seconds(120);
        Assert.Empty(s.CropReverts);
        Assert.Equal(4, s.Crops["Farm"][0].Phase);
    }

    [Fact]
    public void HuyCayBatTuyChon_NguoiMotMinh_CayDuocDatLai()
    {
        var (s, f) = Start(CropRevertOn());
        Cheat(s, 1, 4); s.Seconds(60);
        var r = Assert.Single(s.CropReverts);
        Assert.Equal(1, r.Crops);
        Assert.Equal(1, s.Crops["Farm"][0].Phase);
    }

    [Fact]
    public void CoHostHoacNhieuNguoi_KhongHuyCay()
    {
        var (s, f) = Start(CropRevertOn());
        s.HostAt.Add("Farm");
        Cheat(s, 1, 4); s.Seconds(60);
        Assert.Empty(s.CropReverts);
        Assert.Equal(4, s.Crops["Farm"][0].Phase);
    }

    [Fact]
    public void QuaNgayTruocGioHuy_KhongHuyCayDaLonHopLe()
    {
        var o = CropRevertOn(); o.RevertDelayMinSeconds = 60; o.RevertDelayMaxSeconds = 60;
        var (s, f) = Start(o);
        Cheat(s, 1, 4);
        s.NextDay();
        s.Crops["Farm"] = new List<CropState> { Crop(5) };
        s.Seconds(120);
        Assert.Empty(s.CropReverts);
        Assert.Equal(5, s.Crops["Farm"][0].Phase);
    }

    /// <summary>Máy người chơi ghi đè: ngay sau mỗi lần host đặt lại cây, giá trị cheat quay lại (trong <paramref name="seconds"/> giây).</summary>
    private static void RunWithOverwrite(Sim s, double seconds)
    {
        int seen = s.CropReverts.Count;
        for (int k = 0; k < seconds * 2; k++)
        {
            s.Frames(1);
            if (s.CropReverts.Count > seen) { seen = s.CropReverts.Count; s.Crops["Farm"] = new List<CropState> { Crop(4) }; }
        }
    }

    [Fact]
    public void MayNguoiChoiGhiDeLienTiep_ChuyenSangLamHeoSauBaLan()
    {
        var (s, f) = Start(CropRevertOn());
        Cheat(s, 1, 4);
        RunWithOverwrite(s, 60);
        Assert.True(s.Engine.CropRevertIneffective(f.Id));
        Assert.True(s.KilledCrops >= 1, "sau ba lần bị ghi đè phải chuyển sang làm héo");
        Assert.False(s.CropReverts.Count > 0 && s.KilledCrops == 0);
    }

    [Fact]
    public void BiGhiDeRoiChuyenLamHeo_CayThuHoachSauDo_VanBiPhatTungCay()
    {
        var o = FineLost();
        var (s, f) = Start(o);
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(4) };
        int seen = s.CropReverts.Count;
        for (int k = 0; k < 300 && !s.Engine.CropRevertIneffective(f.Id); k++)
        {
            s.Frames(1);
            if (s.CropReverts.Count > seen) { seen = s.CropReverts.Count; s.Crops["Farm"] = new List<CropState> { Crop(4) }; }
        }
        Assert.True(s.Engine.CropRevertIneffective(f.Id));
        s.Crops["Farm"] = new List<CropState> { Crop(5) }; s.Seconds(1);                       // cheat tiếp rồi thu hoạch trước giờ hủy
        s.Crops["Farm"] = new List<CropState>(); s.Seconds(60);
        Assert.True(s.Engine.GetDebt(f.Id) >= 80);
    }

    [Fact]
    public void CheatLaiLienTuc_MoiLanDeuDuocHuyVeGiaiDoanGoc()
    {
        var o = CropRevertOn(); o.RevertDelayMinSeconds = 3; o.RevertDelayMaxSeconds = 3;
        var (s, f) = Start(o);
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        for (int i = 0; i < 8; i++)
        {
            s.Crops["Farm"] = new List<CropState> { Crop(4 + i) }; s.Seconds(20);          // cheat lại sau khi đã được hủy (không phải ghi đè)
            Assert.Equal(1, s.Crops["Farm"][0].Phase);
        }
        Assert.Equal(8, s.CropReverts.Count);
        Assert.False(s.Engine.CropRevertIneffective(f.Id));
    }

    [Fact]
    public void GhiDeMotHaiLanRoiCheatLai_DemLaiTuDau()
    {
        var (s, f) = Start(CropRevertOn());
        Cheat(s, 1, 4);
        int seen = s.CropReverts.Count;
        for (int k = 0; k < 400 && s.CropReverts.Count < 2; k++)
        {
            s.Frames(1);
            if (s.CropReverts.Count > seen) { seen = s.CropReverts.Count; s.Crops["Farm"] = new List<CropState> { Crop(4) }; }   // ghi đè đúng một lần
        }
        s.Seconds(40);
        Assert.False(s.Engine.CropRevertIneffective(f.Id));
        Assert.Equal(1, s.Crops["Farm"][0].Phase);                                           // lần hủy thứ hai có tác dụng
    }

    [Fact]
    public void DoTreHuyBaGiay_DatDuoc_VaCauHinhVoLyChuanHoa()
    {
        var o = CropRevertOn(); o.RevertDelayMinSeconds = 3; o.RevertDelayMaxSeconds = 3;
        var (s, f) = Start(o);
        Cheat(s, 1, 4); s.Seconds(8);
        Assert.Equal(1, s.Crops["Farm"][0].Phase);
        Assert.Single(s.CropReverts);
    }


    [Fact]
    public void ChiToiMucCaoSauNhieuLanCheat_VanHuyHetVeGiaiDoanGoc_DuDiemDaGiam()
    {
        var o = CropRevertOn(); o.RevertMinLevel = ScoreLevel.High; o.RevertDelayMinSeconds = 60; o.RevertDelayMaxSeconds = 60;
        var (s, f) = Start(o);
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        for (int phase = 2; phase <= 11; phase++)
        {
            s.Crops["Farm"] = new List<CropState> { Crop(phase) }; s.Seconds(20);          // mỗi lần 6 điểm, cần khoảng 8 lần để tới 40 dù điểm giảm dần
            if (phase < 5) Assert.Empty(s.CropReverts);                                      // chưa tới mức Cao thì chưa hủy
        }
        Assert.True(s.Level(f) >= ScoreLevel.High);
        s.Seconds(100);                                                                      // điểm giảm dần nhưng việc hủy đã duyệt vẫn chạy
        Assert.NotEmpty(s.CropReverts);
        Assert.Equal(1, s.Crops["Farm"][0].Phase);                                            // về đúng giai đoạn trước lần cheat đầu
    }

    [Fact]
    public void KhongBaoGioToiMuc_QuaNgayThiBoKeHoach_CayKhongBiDat()
    {
        var o = CropRevertOn(); o.RevertMinLevel = ScoreLevel.VeryHigh;
        var (s, f) = Start(o);
        Cheat(s, 1, 4);
        s.Seconds(120);
        Assert.Empty(s.CropReverts);
        s.NextDay(); s.Seconds(60);
        Assert.Empty(s.CropReverts);
    }

    [Fact]
    public void CayLoaiKhac_KhongBiDatLaiNham()
    {
        var (s, f) = Start(CropRevertOn());
        Cheat(s, 1, 4);
        s.Crops["Farm"] = new List<CropState> { Crop(4, seed: "27") };            // thu hoạch và trồng loại khác ở chỗ đó trước giờ hủy
        s.Seconds(60);
        Assert.Equal(4, s.Crops["Farm"][0].Phase);
    }

    // ---------- Làm héo cây và phạt cây không hủy được ----------

    private static GuardOptions KillMode() { var o = CropRevertOn(); o.CropRevertMode = CropRevertMode.Kill; o.RevertDelayMinSeconds = 5; o.RevertDelayMaxSeconds = 5; return o; }

    [Fact]
    public void CheDoLamHeo_ChiLamHeoDungCayBiCheat_KhongDungCayKhac()
    {
        var (s, f) = Start(KillMode());
        s.Crops["Farm"] = new List<CropState> { Crop(1), new(12, 10, "24", 3, 0, false, false), new(14, 10, "27", 2, 1, false, false) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(4), new(12, 10, "24", 3, 0, false, false), new(14, 10, "27", 2, 1, false, false) };   // chỉ cây (10,10) bị cheat
        s.Seconds(60);
        Assert.True(s.Crops["Farm"][0].Dead);
        Assert.False(s.Crops["Farm"][1].Dead); Assert.False(s.Crops["Farm"][2].Dead);
        Assert.Equal(1, s.KilledCrops);
    }

    [Fact]
    public void CheDoMacDinh_LaDatLaiGiaiDoan_KhongLamHeo()
    {
        Assert.Equal(CropRevertMode.Reset, new GuardOptions().CropRevertMode);
        var (s, f) = Start(CropRevertOn());
        Cheat(s, 1, 4); s.Seconds(60);
        Assert.False(s.Crops["Farm"][0].Dead); Assert.Equal(1, s.Crops["Farm"][0].Phase);
    }

    private static GuardOptions FineLost() { var o = CropRevertOn(); o.FineLostCrops = true; o.FineTakeFromWallet = false; o.LostCropFineGold = 80; o.RevertDelayMinSeconds = 5; o.RevertDelayMaxSeconds = 5; return o; }

    [Fact]
    public void ThuHoachNhanhTruocGioHuy_MoiCayMatBiPhat80()
    {
        var (s, f) = Start(FineLost());
        s.Crops["Farm"] = new List<CropState> { Crop(1), new(12, 10, "24", 1, 0, false, false) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(4), new(12, 10, "24", 4, 0, false, false) }; s.Seconds(2);   // cheat cả hai cây
        s.Crops["Farm"] = new List<CropState>();                                                                  // thu hoạch ngay trước giờ hủy
        s.Seconds(60);
        Assert.Equal(160, s.Engine.GetDebt(f.Id));
        var fine = Assert.Single(s.Engine.TakeFines());
        Assert.Equal(160, fine.Amount);
        Assert.Contains("2 cây", fine.Reason);
    }

    [Fact]
    public void CheatLaiNhieuLan_CayMatChiPhatMotLanMoiCay()
    {
        var (s, f) = Start(FineLost());
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        for (int i = 0; i < 3; i++) { s.Crops["Farm"] = new List<CropState> { Crop(4 + i) }; s.Seconds(2); }   // ba lần cheat tạo ba kế hoạch cho cùng một cây
        s.Crops["Farm"] = new List<CropState>();
        s.Seconds(60);
        Assert.Equal(80, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void CayDaDuocDatLaiTuKeHoachKhac_KhongTinhLaMat()
    {
        var (s, f) = Start(FineLost());
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        for (int i = 0; i < 3; i++) { s.Crops["Farm"] = new List<CropState> { Crop(4 + i) }; s.Seconds(2); }
        s.Seconds(60);                                                                                              // cây còn đó, được đặt lại bằng kế hoạch đầu, các kế hoạch sau thấy không còn lớn hơn
        Assert.Equal(1, s.Crops["Farm"][0].Phase);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void CheDoLamHeo_CayDaChetTuKeHoachTruoc_KhongTinhLaMat()
    {
        var o = KillMode(); o.FineLostCrops = true;
        var (s, f) = Start(o);
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        for (int i = 0; i < 3; i++) { s.Crops["Farm"] = new List<CropState> { Crop(4 + i) }; s.Seconds(2); }
        s.Seconds(60);
        Assert.True(s.Crops["Farm"][0].Dead);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void PhatCayMat_MacDinhTat_ViChungKhongPhat()
    {
        var def = new GuardOptions();
        Assert.False(def.FineLostCrops); Assert.Equal(80, def.LostCropFineGold);
        var (s, f) = Start(CropRevertOn());                                                                          // không bật phạt
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(4) }; s.Seconds(2); s.Crops["Farm"] = new List<CropState>(); s.Seconds(60);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
        var (s2, f2) = Start(FineLost()); f2.SeparateWallet = false; s2.Rebase(f2);
        s2.Crops["Farm"] = new List<CropState> { Crop(1) }; s2.Seconds(3);
        s2.Crops["Farm"] = new List<CropState> { Crop(4) }; s2.Seconds(2); s2.Crops["Farm"] = new List<CropState>(); s2.Seconds(60);
        Assert.Equal(0, s2.Engine.GetDebt(f2.Id));
    }

    [Fact]
    public void TienPhatCayMat_TruDanTheoKhoanVay_VanCoViSinhTon()
    {
        var (s, f) = Start(FineLost());
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(4) }; s.Seconds(2); s.Crops["Farm"] = new List<CropState>(); s.Seconds(60);
        Assert.Equal(80, s.Engine.GetDebt(f.Id));
        s.ShippingBin(f, 100); f.Money += 100; s.Seconds(3);
        Assert.True(f.Money >= 300);
        Assert.True(s.Engine.GetDebt(f.Id) < 80);
    }

    // ---------- Trừ ngay từ ví khi bị phạt ----------

    private static GuardOptions FineNow() { var o = CropRevertOn(); o.FineLostCrops = true; o.LostCropFineGold = 80; o.RevertDelayMinSeconds = 5; o.RevertDelayMaxSeconds = 5; return o; }

    private static void LoseOneCrop(Sim s)
    {
        s.Crops["Farm"] = new List<CropState> { Crop(1) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { Crop(4) }; s.Seconds(2);
        s.Crops["Farm"] = new List<CropState>(); s.Seconds(60);                              // thu hoạch trước giờ hủy
    }

    [Fact]
    public void PhatCayMat_TruNgayTuViPhanVuotMucChua()
    {
        var (s, f) = Start(FineNow());
        f.Money = 2_000; s.Rebase(f);
        LoseOneCrop(s);
        Assert.Equal(1_920, f.Money);                                                         // trừ ngay 80g từ ví
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
        Assert.Contains(s.DebtPaid, p => p.Paid == 80);
    }

    [Fact]
    public void PhatCayMat_ViItHonMucChua_ChiTruPhanVuot_PhanConLaiThanhNo()
    {
        var (s, f) = Start(FineNow());
        f.Money = 330; s.Rebase(f);                                                            // chỉ 30g vượt mức chừa 300g
        LoseOneCrop(s);
        Assert.Equal(300, f.Money);
        Assert.Equal(50, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void PhatCayMat_ViDuoiMucChua_KhongTruGi_ThanhNoHet()
    {
        var (s, f) = Start(FineNow());
        f.Money = 200; s.Rebase(f);
        LoseOneCrop(s);
        Assert.Equal(200, f.Money);
        Assert.Equal(80, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void TatTruNgay_KhoanPhatChiThanhNo()
    {
        var o = FineNow(); o.FineTakeFromWallet = false;
        var (s, f) = Start(o);
        f.Money = 2_000; s.Rebase(f);
        LoseOneCrop(s);
        Assert.Equal(2_000, f.Money);
        Assert.Equal(80, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void PhatDiChuyen_CungTruNgayTuVi()
    {
        var o = new GuardOptions { EnableMovementFine = true, FineGoldMovement = 500, MovementFineMinLevel = ScoreLevel.Low, MovementFineCooldownSeconds = 600 };
        var (s, f) = Start(o);
        f.Money = 2_000; s.Rebase(f);
        f.BuffSpeed = 10; s.Seconds(40);
        Assert.Equal(1_500, f.Money);                                                          // phạt 500g trừ ngay
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void PhatTruNgay_ViChung_KhongBaoGioTru()
    {
        var (s, f) = Start(FineNow());
        f.SeparateWallet = false; f.Money = 2_000; s.Rebase(f);
        LoseOneCrop(s);
        Assert.Equal(2_000, f.Money);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    // ---------- Phạt ----------

    [Fact]
    public void PhatCacLuatMoi_ChiKhiBatCongTacRieng()
    {
        var o = new GuardOptions { EnableMovementFine = true, MovementFineMinLevel = ScoreLevel.Low, MovementFineCooldownSeconds = 0 };
        var (s, f) = Start(o);
        s.Watered["Farm"] = 0; s.Seconds(3);
        for (int i = 1; i <= 3; i++) { s.Watered["Farm"] = i * 60; s.Seconds(3); }
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
        var o2 = new GuardOptions { EnableMovementFine = true, FineGoldWater = 500, MovementFineMinLevel = ScoreLevel.Low, MovementFineCooldownSeconds = 0 };
        var (s2, f2) = Start(o2);
        s2.Watered["Farm"] = 0; s2.Seconds(3);
        for (int i = 1; i <= 3; i++) { s2.Watered["Farm"] = i * 60; s2.Seconds(3); }
        Assert.True(s2.Engine.GetDebt(f2.Id) >= 500);
    }

    [Fact]
    public void CauHinhVoLy_ChuanHoa()
    {
        var o = new GuardOptions { AutoWaterMinTiles = 0, AutoWaterMaxWithCan = -1, IridiumBurst = 0 };
        Assert.True(o.Normalize());
        Assert.Equal(1, o.AutoWaterMinTiles); Assert.Equal(1, o.AutoWaterMaxWithCan); Assert.Equal(1, o.IridiumBurst);
    }
}
