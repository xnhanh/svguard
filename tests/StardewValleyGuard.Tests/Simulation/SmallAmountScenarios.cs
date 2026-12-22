using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Gom khoản nhỏ: cheat chia nhỏ (cộng 100g liên tục) vẫn bị hủy khi người đó tới mức, không bắt nhầm người chơi bình thường.</summary>
public class SmallAmountScenarios
{
    private static GuardOptions On(int cap = 6) => new()
    {
        EnableStealthRevert = true, RevertDelayMinSeconds = 20, RevertDelayMaxSeconds = 90, RevertMaxPerFarmerPerDay = cap,
    };

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? On());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    private static void WaitForReverts(Sim s) => s.Seconds(150);

    [Fact]
    public void Cong100gLienTuc_600Lan_BiHuyHet()
    {
        var (s, f) = Start();
        for (int i = 0; i < 600; i++) { f.Money += 100; s.Seconds(1); }               // 60.000g chia nhỏ (trước đây: không hủy gì)
        WaitForReverts(s);
        Assert.Equal(500, f.Money);                                                    // về đúng số cũ
        Assert.NotEmpty(s.Reverts);
        Assert.Equal(60_000, s.Reverts.Sum(r => r.Applied.Amount));
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
        Assert.DoesNotContain(f.Id, s.RevertIneffective);                              // hủy nhỏ lặp lại không bị nhầm là "ghi đè"
    }

    [Fact]
    public void Cong100gLienTuc_KhongBiChanBoiHanMucMoiNgay()
    {
        var (s, f) = Start(On(cap: 2));
        for (int i = 0; i < 600; i++) { f.Money += 100; s.Seconds(1); }
        WaitForReverts(s);
        Assert.Equal(500, f.Money);                                                    // việc hủy toàn khoản nhỏ không tốn hạn mức
    }

    [Fact]
    public void Cong100gNhanh_MoiLanChup_VanBiHuy()
    {
        var (s, f) = Start();
        for (int i = 0; i < 1200; i++) { f.Money += 100; s.Frames(1); }                // mỗi nửa giây
        WaitForReverts(s);
        Assert.Equal(500, f.Money);
    }

    [Fact]
    public void Cong100gRoiTieuHet_PhanChuaLayLaiThanhNo()
    {
        var (s, f) = Start();
        for (int i = 0; i < 600; i++) { f.Money += 100; s.Seconds(1); }
        f.Money = 0;                                                                    // tiêu sạch trước khi hủy kịp
        WaitForReverts(s);
        Assert.Equal(0, f.Money);
        Assert.True(s.Engine.GetDebt(f.Id) > 0);                                       // phần chưa lấy lại được thành nợ
    }

    [Fact]
    public void Cong100gRatCham_KhongBaoGioToiMuc_KhongBiHuy()
    {
        var (s, f) = Start();
        for (int i = 0; i < 8; i++) { f.Money += 100; s.Seconds(300); }               // mỗi 5 phút một lần: điểm giảm dần, không tích lũy tới mức Cao
        WaitForReverts(s);
        Assert.Empty(s.Reverts); Assert.Equal(500 + 800, f.Money);
    }

    [Fact]
    public void ItKhoanNho_ChuaToiMucCao_KhongBiHuy()
    {
        var (s, f) = Start();
        for (int i = 0; i < 40; i++) { f.Money += 100; s.Seconds(1); }                // 4.000g = 8 điểm: mức Thấp
        WaitForReverts(s);
        Assert.Empty(s.Reverts); Assert.Equal(4_500, f.Money);
    }

    [Fact]
    public void KhoanNhoQuaCuaSoGom_KhongBiKeoVaoLanHuy()
    {
        var (s, f) = Start();
        for (int i = 0; i < 5; i++) { f.Money += 300; s.Seconds(1); }
        s.Seconds(1000);                                                               // quá cửa sổ gom 15 phút
        f.Money += 100_000; WaitForReverts(s);
        Assert.Equal(500 + 1500, f.Money);                                             // chỉ hủy khoản lớn; khoản nhỏ cũ đã rơi khỏi cửa sổ
    }

    [Fact]
    public void NguoiChoiBinhThuong_BanDoLienTuc_KhongBiGomHayHuy()
    {
        var s = new Sim(On());
        var good = s.Join(4, "huy"); s.Seconds(5);
        for (int i = 0; i < 300; i++)
        {
            good.Set("(O)24", "Parsnip", 1, 35, -75); s.Rebase(good);
            good.Remove("(O)24", 1); good.Money += 35; s.Seconds(1);                   // mỗi giây bán một món, có nguồn hợp lệ
        }
        WaitForReverts(s);
        Assert.Empty(s.For(good)); Assert.Empty(s.Reverts); Assert.Equal(500 + 300 * 35, good.Money);
    }

    [Fact]
    public void HaiNguoi_MotNguoiCongNhoLienTuc_NguoiKiaKhongBiDung()
    {
        var s = new Sim(On());
        var cheat = s.Join(3, "nhi"); var good = s.Join(4, "huy"); s.Seconds(5);
        for (int i = 0; i < 600; i++) { cheat.Money += 100; s.Seconds(1); }
        WaitForReverts(s);
        Assert.Equal(500, cheat.Money); Assert.Equal(500, good.Money);
        Assert.All(s.Reverts, r => Assert.Equal(cheat.Id, r.FarmerId));
    }

    [Fact]
    public void ViChung_CongNhoLienTuc_KhongBiTruTien()
    {
        var s = new Sim(On());
        var f = s.Join(3, "nhi"); f.SeparateWallet = false; s.Rebase(f); s.Seconds(5);
        for (int i = 0; i < 600; i++) { f.Money += 100; s.Seconds(1); }
        WaitForReverts(s);
        Assert.Empty(s.Reverts); Assert.Equal(60_500, f.Money);                        // ví chung: không bao giờ trừ
    }

    [Fact]
    public void MacDinhTat_CongNhoLienTuc_KhongBiHuy()
    {
        var (s, f) = Start(new GuardOptions());
        for (int i = 0; i < 600; i++) { f.Money += 100; s.Seconds(1); }
        WaitForReverts(s);
        Assert.Empty(s.Reverts); Assert.Equal(60_500, f.Money);
    }

    [Fact]
    public void KhoanTienVaoCungLucVoiViecHuy_KhongBiNuotTrongSoGiamRong()
    {
        var (s, f) = Start();
        f.Money += 100_000;
        while (s.Reverts.Count == 0) s.Frames(1);                                       // tới đúng lúc host vừa hủy
        int before = s.For(f, "tao-tien").Count;
        f.Money += 100; s.Settle();                                                     // khoản vào ngay sau đó: trước đây bị trừ lẫn vào số giảm ròng và biến mất
        Assert.True(s.For(f, "tao-tien").Count > before);
    }

    // ---------- Ví gom ghi ra file ----------

    [Fact]
    public void ViGomGhiRaFile_MoLaiGame_KhoanNhoCuVanBiHuyCungLucTuiMuc()
    {
        var (s, f) = Start();
        for (int i = 0; i < 50; i++) { f.Money += 100; s.Seconds(1); }                 // 5.000g: 10 điểm, chưa tới mức Cao
        s.Seconds(5);
        var saved = s.Engine.ExportPool(s.Tick);                                        // ghi ra file khi tắt game
        Assert.Equal(50, saved.Count);
        Assert.Empty(s.Reverts);

        var s2 = new Sim(On());                                                         // mở lại game
        var f2 = s2.Join(3, "nhi"); s2.Seconds(3);
        f2.Money = 5_500; s2.Rebase(f2);                                                // 5.000g cheat vẫn còn trong save
        s2.Engine.ImportPool(saved, s2.Tick);
        f2.Money += 100_000; WaitForReverts(s2);                                        // lên mức Cao: hủy gộp cả ví gom đã nhập
        Assert.Equal(500, f2.Money);
        Assert.Equal(105_000, Assert.Single(s2.Reverts).Applied.Amount);
    }

    [Fact]
    public void ViGomKhongGhiRa_ThiKhoanNhoCuMat_DoiChungChoGhiRaFile()
    {
        var (s, f) = Start();
        for (int i = 0; i < 50; i++) { f.Money += 100; s.Seconds(1); }
        var s2 = new Sim(On());
        var f2 = s2.Join(3, "nhi"); s2.Seconds(3);
        f2.Money = 5_500; s2.Rebase(f2);
        f2.Money += 100_000; WaitForReverts(s2);                                        // không nhập ví gom: chỉ hủy khoản lớn
        Assert.Equal(5_500, f2.Money);
    }

    [Fact]
    public void ViGomQuaCuaSoKhiMoLai_KhongNhap()
    {
        var o = On();
        var e = new GuardEngine(o, new System.Random(1));
        e.ImportPool(new[] { new PoolEntryDto(3, RevertKind.Money, "", -1, 5_000, 10, 1000 * 60L) }, 0);   // đã 1.000 giây: quá cửa sổ 900 giây
        Assert.Empty(e.ExportPool(0));
        e.ImportPool(new[] { new PoolEntryDto(3, RevertKind.Money, "", -1, 5_000, 10, 100 * 60L) }, 0);    // mới 100 giây: còn trong cửa sổ
        Assert.Single(e.ExportPool(0));
    }

    [Fact]
    public void ViGomXuatChiGomKhoanConTrongCuaSo_VaDoiPhienBanKhiThayDoi()
    {
        var (s, f) = Start();
        int v0 = s.Engine.RevertQueueVersion;
        f.Money += 300; s.Seconds(4);
        Assert.True(s.Engine.RevertQueueVersion > v0);                                  // ví gom đổi nên lớp mod ghi lại file
        Assert.Single(s.Engine.ExportPool(s.Tick));
        s.Seconds(1000);
        Assert.Empty(s.Engine.ExportPool(s.Tick));                                      // quá cửa sổ gom thì không xuất
    }
}
