using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>
/// Cheat di chuyển: đo tốc độ theo đồng hồ thật, luật đọc buff tốc độ đã đồng bộ, và (tùy chọn) phạt tiền qua hệ thống nợ.
/// Host không thể kéo người chơi về hay xóa buff, nên phạt tiền là phản ứng duy nhất, mặc định tắt.
/// </summary>
public class MovementFineScenarios
{
    private static GuardOptions Fine() => new() { EnableMovementFine = true, FineGoldMovement = 500, FineTakeFromWallet = false };

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    // ---------- Đo theo đồng hồ thật ----------

    [Fact]
    public void HostGiat30Fps_NguoiChoiChayBinhThuong_KhongBiBao()
    {
        var (s, f) = Start();
        s.MsPerTick = 100.0 / 3;                                   // host chỉ chạy 30 khung hình mỗi giây: mỗi tick của host dài gấp đôi thời gian thật
        s.Walk(f, 11, 60);                                         // người chơi vẫn chạy 5,5 pixel mỗi 1/60 giây thật, host đếm được 11 mỗi tick
        s.Settle();
        Assert.Empty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void HostGiat_KhongCoDongHoThat_ThiBaoNham_ChungMinhLyDoDoBangDongHoThat()
    {
        var (s, f) = Start();
        s.Walk(f, 11, 60);                                         // cùng chuyển động nhưng chỉ có tick: trông như chạy quá nhanh
        Assert.NotEmpty(s.For(f, "di-chuyen"));
    }
    [Fact]
    public void KhongCoDongHoThat_TinhTheoTickNhuCu()
    {
        var (s, f) = Start();
        s.Walk(f, 16.5, 40);                                       // cheat +10 trên chạy bộ
        Assert.NotEmpty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void CheatTocDoVua_DiBo_BayGioBiBat()
    {
        var (s, f) = Start();
        s.Walk(f, 11.5, 40);                                       // trước đây ngưỡng 14 bỏ lọt
        Assert.NotEmpty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void CuoiNguaCheatTocDo_BayGioBiBat_CuoiNguaThuongThiKhong()
    {
        var (s, f) = Start(); f.Mounted = true;
        s.Walk(f, 11.5, 40); s.Settle();
        Assert.Empty(s.For(f, "di-chuyen"));
        s.Walk(f, 22.6, 40);                                       // ngựa cộng cheat +10 (ngưỡng cũ 24 bỏ lọt)
        Assert.NotEmpty(s.For(f, "di-chuyen"));
    }

    // ---------- Luật buff tốc độ ----------

    [Fact]
    public void BuffTocDoHopLe_KhongBiBat()
    {
        var (s, f) = Start(); f.BuffSpeed = 3;                     // cà phê, thức ăn
        s.Seconds(120);
        Assert.Empty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void BuffTocDo10_BiBat_KhongPhuThuocViTri()
    {
        var (s, f) = Start(); f.BuffSpeed = 10;                    // đứng yên vẫn bị bắt vì đọc thẳng buff
        s.Seconds(5);
        var found = s.For(f, "di-chuyen");
        Assert.NotEmpty(found);
        Assert.Contains("buff tốc độ", found[0].Summary);
    }

    [Fact]
    public void BuffTocDoVuotMucThoang_KhongBiBat()
    {
        var (s, f) = Start(); f.BuffSpeed = 10; s.Frames(1);       // chỉ một lần chụp (nhiễu đồng bộ)
        f.BuffSpeed = 0; s.Seconds(60);
        Assert.Empty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void BuffTocDo_NhacLaiSauKhoangThoiGian_KhongDonMoiLanChup()
    {
        var (s, f) = Start(); f.BuffSpeed = 10;
        s.Seconds(65);
        int n = s.For(f, "di-chuyen").Count;
        Assert.InRange(n, 2, 4);                                   // khoảng mỗi 30 giây một lần
    }

    [Fact]
    public void KhongDocDuocBuff_ThiBoQuaLuatBuff()
    {
        var (s, f) = Start();
        s.Seconds(60);
        Assert.Empty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void MaBuffLa_CongDiemNhe_MotLanMoiMa()
    {
        var (s, f) = Start(); f.UnknownBuffs.Add("CJBCheatsMenu_Speed"); f.BuffSpeed = 0;
        s.Seconds(60);
        var found = s.For(f, "di-chuyen");
        Assert.Single(found);
        Assert.Equal(1, found[0].Points);
        f.UnknownBuffs.Add("ModKhac"); s.Seconds(10);
        Assert.Equal(2, s.For(f, "di-chuyen").Count);
    }

    [Fact]
    public void TatLuatBuff_ThiKhongDocBuff()
    {
        var o = new GuardOptions { EnableBuffSpeedRule = false };
        var (s, f) = Start(o); f.BuffSpeed = 10; f.UnknownBuffs.Add("x");
        s.Seconds(60);
        Assert.Empty(s.For(f, "di-chuyen"));
    }

    // ---------- Phạt tiền ----------

    /// <summary>Hack tốc độ kéo dài tới mức Cao (nhiều lần bị bắt cộng dồn).</summary>
    private static void HackToHigh(Sim s, SimFarmer f)
    {
        f.BuffSpeed = 10;
        for (int i = 0; i < 12 && s.Engine.GetDebt(f.Id) == 0; i++) s.Seconds(35);
    }

    [Fact]
    public void MacDinh_KhongPhat()
    {
        var o = new GuardOptions();
        Assert.False(o.EnableMovementFine);
        Assert.Equal(50, o.FineGoldMovement); Assert.Equal(10, o.FineGoldCrop); Assert.Equal(0, o.FineGoldEnergy);
        Assert.Equal(ScoreLevel.High, o.MovementFineMinLevel);
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(600);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void BatTuyChon_BiBatOMucCao_ThanhNo500()
    {
        var (s, f) = Start(Fine());
        HackToHigh(s, f);
        Assert.Equal(500, s.Engine.GetDebt(f.Id));
        Assert.Equal(500, Assert.Single(s.Engine.TakeFines()).Amount);
    }

    [Fact]
    public void ChuaToiMucCao_ChuaPhat()
    {
        var o = Fine(); o.MovementFineMinLevel = ScoreLevel.VeryHigh;
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(35 * 3);                       // vài lần bắt: mới ở mức thấp hơn
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void KhongPhatQuaSoLanMoiNgay_VaCoThoiGianCho()
    {
        var o = Fine(); o.MovementFineMaxPerDay = 2; o.MovementFineCooldownSeconds = 60; o.MovementFineMinLevel = ScoreLevel.Low;
        var (s, f) = Start(o);
        f.BuffSpeed = 10;
        s.Seconds(600);
        Assert.Equal(1_000, s.Engine.GetDebt(f.Id));               // chỉ 2 lần trong một ngày game
        Assert.Equal(2, s.Engine.TakeFines().Count);
    }

    [Fact]
    public void NgayMoi_DuocPhatTiep()
    {
        var o = Fine(); o.MovementFineMaxPerDay = 1; o.MovementFineCooldownSeconds = 0; o.MovementFineMinLevel = ScoreLevel.Low;
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(120);
        Assert.Equal(500, s.Engine.GetDebt(f.Id));
        s.NextDay(); s.Seconds(120);
        Assert.Equal(1_000, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void ViChung_KhongPhat()
    {
        var o = Fine(); o.MovementFineMinLevel = ScoreLevel.Low;
        var (s, f) = Start(o); f.SeparateWallet = false; s.Rebase(f);
        f.BuffSpeed = 10; s.Seconds(300);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void ChiPhatCheatDiChuyen_KhongPhatDiXuyenTuongHayMaBuffLa()
    {
        var o = Fine(); o.MovementFineMinLevel = ScoreLevel.Low; o.WallStreak = 2; o.WallPoints = 10;
        var (s, f) = Start(o);
        f.InsideWall = true; s.Walk(f, 3, 40); f.InsideWall = false;
        f.UnknownBuffs.Add("a"); f.UnknownBuffs.Add("b"); s.Seconds(30);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void TienPhatTruDanTheoKhoanVay_VanSongDuoc()
    {
        var o = Fine(); o.MovementFineMinLevel = ScoreLevel.Low;
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(40); f.BuffSpeed = 0;
        Assert.Equal(500, s.Engine.GetDebt(f.Id));
        s.ShippingBin(f, 1_000); f.Money += 1_000; s.Seconds(3);
        Assert.True(f.Money >= 300);                               // luôn còn để mua hạt giống
        Assert.True(s.Engine.GetDebt(f.Id) < 500);                 // nợ giảm dần
    }

    [Fact]
    public void ThaNo_XoaKhoanPhat()
    {
        var o = Fine(); o.MovementFineMinLevel = ScoreLevel.Low;
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(40); f.BuffSpeed = 0;
        Assert.Equal(500, s.Engine.ForgiveDebt(f.Id));
    }

    [Fact]
    public void CauHinhVoLy_ChuanHoa()
    {
        var o = new GuardOptions { FineGoldMovement = -1, MovementFineMaxPerDay = -3, BuffSpeedMax = -2 };
        Assert.True(o.Normalize());
        Assert.Equal(0, o.FineGoldMovement); Assert.Equal(0, o.MovementFineMaxPerDay); Assert.Equal(0, o.BuffSpeedMax);
    }
}
