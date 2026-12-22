using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>
/// Nợ chạy như khoản vay có phạt, để người chơi vẫn sống được: chỉ trừ một phần mỗi khoản tiền vào, luôn chừa mức tiền tối thiểu,
/// phạt một lần khi tạo nợ, lãi mỗi ngày (tùy chọn, có trần) và mức trả tối thiểu cuối ngày (tùy chọn). Dùng giá trị mặc định của mod.
/// </summary>
public class LoanScenarios
{
    private static GuardOptions Def() => new() { EnableStealthRevert = true, RevertDelayMinSeconds = 20, RevertDelayMaxSeconds = 90, FineTakeFromWallet = false };   // khoản vay: chỉ trừ từ các khoản tiền vào

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? Def());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    /// <summary>Cheat 100.000g rồi tiêu sạch ví trước giờ hủy: toàn bộ 100.000g thành nợ, ví về 0.</summary>
    private static void MakeDebt(Sim s, SimFarmer f)
    {
        f.Money += 100_000; s.Seconds(6); f.Money = 0; s.Seconds(150);
    }

    [Fact]
    public void MacDinh_LaVayCoPhat_KhongPhaiTruHet()
    {
        var o = Def();
        Assert.Equal(50, o.RevertDebtPercentOfGain);
        Assert.Equal(300, o.RevertDebtKeepMoney);
        Assert.Equal(10, o.RevertDebtPenaltyPercent);
        Assert.Equal(0, o.RevertDebtDailyInterestPercent);
        Assert.Equal(0, o.RevertDebtDayEndMinPercent);
        Assert.Equal(30, o.RevertDebtMaxExtraPercent);
    }

    [Fact]
    public void TaoNo_CongPhiPhatMotLan()
    {
        var (s, f) = Start();
        MakeDebt(s, f);
        Assert.Equal(100_000, Assert.Single(s.DebtCreated).Amount);        // phần gian lận chưa hủy được
        Assert.Equal(110_000, s.Engine.GetDebt(f.Id));                     // cộng phạt 10%
        Assert.Equal(10_000, s.Engine.LastDebtPenalty);
    }

    [Fact]
    public void KhongPhat_KhiDatBangKhong()
    {
        var o = Def(); o.RevertDebtPenaltyPercent = 0;
        var (s, f) = Start(o);
        MakeDebt(s, f);
        Assert.Equal(100_000, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void ChiTruMotPhanMoiKhoanTienVao()
    {
        var (s, f) = Start();
        MakeDebt(s, f);
        f.Money += 1_000; s.Seconds(3);
        Assert.Equal(500, f.Money);                                         // trả nửa, giữ nửa
        Assert.Equal(109_500, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void LuonChuaMucToiThieuTrongVi()
    {
        var (s, f) = Start();
        MakeDebt(s, f);                                                     // ví 0
        f.Money += 400; s.Seconds(3);
        Assert.Equal(300, f.Money);                                         // nửa của 400 là 200, nhưng chỉ trừ được 100 để còn 300
        Assert.Equal(109_900, s.Engine.GetDebt(f.Id));
        f.Money += 100; s.Seconds(3);                                       // ví 400: chỉ trừ tới 300
        Assert.Equal(350, f.Money);                                         // trừ 50 (nửa của 100), ví vẫn trên 300
    }

    [Fact]
    public void NguoiChoiVanSongDuoc_KiemTienMoiNgayDuMuaHatGiong()
    {
        var (s, f) = Start();
        MakeDebt(s, f);
        for (int day = 0; day < 10; day++)
        {
            s.ShippingBin(f, 1_000); f.Money += 1_000; s.Seconds(3);        // thu nhập hợp lệ một ngày (bán hàng)
            Assert.True(f.Money >= 300, $"ngày {day}: ví {f.Money}");     // luôn còn tối thiểu để mua hạt giống, thức ăn
            f.Money -= 250; s.Seconds(2);                                   // mua sắm bình thường
            f.Items.Clear();
            Assert.True(f.Money >= 50);
        }
        Assert.True(s.Engine.GetDebt(f.Id) < 110_000);                      // nợ vẫn giảm dần
        Assert.Empty(s.Skipped);
    }

    [Fact]
    public void VayHetMucToiThieu_ThiKhongTruGiLanNua()
    {
        var (s, f) = Start();
        MakeDebt(s, f);
        f.Money = 300; s.Seconds(2);                                        // đúng mức tối thiểu (không phải khoản tiền vào hợp lệ để trừ)
        f.Money += 100; s.Seconds(3);                                       // nửa của 100 là 50: ví 400 còn trên 300
        Assert.Equal(350, f.Money);
    }

    [Fact]
    public void LaiMacDinhTat_KhongDoiNoCuoiNgay()
    {
        var (s, f) = Start();
        MakeDebt(s, f);
        s.EndDay();
        Assert.Equal(110_000, s.Engine.GetDebt(f.Id)); Assert.Empty(s.Interest);
    }

    [Fact]
    public void LaiMoiNgay_CongVaoNo_CoTran()
    {
        var o = Def(); o.RevertDebtDailyInterestPercent = 5;
        var (s, f) = Start(o);
        MakeDebt(s, f);                                                     // gốc 100.000, phạt 10.000, trần thêm 30.000 → còn 20.000 cho lãi
        s.EndDay();
        Assert.Equal(115_500, s.Engine.GetDebt(f.Id));                      // 5% của 110.000 = 5.500
        for (int i = 0; i < 30; i++) s.EndDay();
        Assert.Equal(130_000, s.Engine.GetDebt(f.Id));                      // chạm trần: gốc + 30% gốc, không phình thêm
        Assert.Equal(20_000, s.Interest.Sum(x => x.Amount));
    }

    [Fact]
    public void TranPhatVaLai_TinhTheoGocDaGhiRaFile()
    {
        var o = Def(); o.RevertDebtDailyInterestPercent = 10;
        var (s, f) = Start(o);
        MakeDebt(s, f);
        var saved = s.Engine.ExportDebts();
        var e2 = new GuardEngine(o, new System.Random(1));
        e2.ImportDebts(saved);                                              // mở lại game
        Assert.Equal(110_000, e2.GetDebt(f.Id));
        var again = e2.ExportDebts().Single();
        Assert.Equal(100_000, again.Principal); Assert.Equal(10_000, again.Extra);
        var e3 = new GuardEngine(o, new System.Random(1));
        e3.ImportDebts(new[] { new DebtDto(7, "x", 5_000) });               // file cũ không có gốc
        Assert.Equal(5_000, e3.ExportDebts().Single().Principal);
        var interest = e3.EndOfDay(0);                                      // không có tiền vào trong ngày: chỉ cộng lãi, giới hạn theo gốc
        Assert.True(e3.GetDebt(7) <= 5_000 + 1_500);
    }

    [Fact]
    public void TraToiThieuCuoiNgay_ChiKhiCoKiemTien()
    {
        var o = Def(); o.RevertDebtPercentOfGain = 0; o.RevertDebtDayEndMinPercent = 50;
        var (s, f) = Start(o);
        MakeDebt(s, f);
        s.EndDay();                                                         // không kiếm gì trong ngày
        Assert.Equal(110_000, s.Engine.GetDebt(f.Id));
        f.Money += 2_000; s.Seconds(3);                                     // lúc nhận không bị trừ (tỉ lệ 0)
        Assert.Equal(2_000, f.Money);
        s.EndDay();
        Assert.Equal(1_000, f.Money);                                       // cuối ngày trả 50% số đã kiếm
        Assert.Equal(109_000, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void TraToiThieuCuoiNgay_TinhCaPhanDaTruLucNhan_VaChuaVi()
    {
        var o = Def(); o.RevertDebtDayEndMinPercent = 50;                   // đã trừ 50% lúc nhận
        var (s, f) = Start(o);
        MakeDebt(s, f);
        f.Money += 2_000; s.Seconds(3);
        Assert.Equal(1_000, f.Money);
        s.EndDay();
        Assert.Equal(1_000, f.Money);                                       // đã trả đủ mức tối thiểu trong ngày, không trừ thêm
        var o2 = Def(); o2.RevertDebtPercentOfGain = 0; o2.RevertDebtDayEndMinPercent = 100;
        var (s2, f2) = Start(o2);
        MakeDebt(s2, f2);
        f2.Money += 500; s2.Seconds(3);
        s2.EndDay();
        Assert.Equal(300, f2.Money);                                        // đòi 100% nhưng vẫn chừa 300g
    }

    [Fact]
    public void ViChung_KhongBaoGioTruTien()
    {
        var o = Def();
        var (s, f) = Start(o);
        f.SeparateWallet = false; s.Rebase(f);
        f.Money += 100_000; s.Seconds(150);
        Assert.Equal(100_500, f.Money);                                     // ví chung: không hủy, không nợ
        s.EndDay();
        Assert.Equal(100_500, f.Money);
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void HostThaNo_ThiKhongConTruGiCa()
    {
        var o = Def(); o.RevertDebtDailyInterestPercent = 5; o.RevertDebtDayEndMinPercent = 50;
        var (s, f) = Start(o);
        MakeDebt(s, f);
        Assert.Equal(110_000, s.Engine.ForgiveDebt(f.Id));
        f.Money += 1_000; s.Seconds(3); s.EndDay();
        Assert.Equal(1_000, f.Money); Assert.Empty(s.Interest);
    }

    [Fact]
    public void TatHuyNgam_ThiLaiVaTraToiThieuKhongChay()
    {
        var o = new GuardOptions { EnableStealthRevert = false, RevertDebtDailyInterestPercent = 5, RevertDebtDayEndMinPercent = 50 };
        var e = new GuardEngine(o, new System.Random(1));
        e.ImportDebts(new[] { new DebtDto(3, "nhi", 10_000, 10_000, 0) });
        Assert.Empty(e.EndOfDay(0));
        Assert.Equal(10_000, e.GetDebt(3)); Assert.Empty(e.TakeDebtPayments());
    }

    [Fact]
    public void CauHinhVoLy_DuocSuaKhiChuanHoa()
    {
        var o = new GuardOptions { RevertDebtKeepMoney = -5, RevertDebtPenaltyPercent = 900, RevertDebtDailyInterestPercent = -1, RevertDebtMaxExtraPercent = 9999, RevertDebtDayEndMinPercent = 500 };
        Assert.True(o.Normalize());
        Assert.Equal(0, o.RevertDebtKeepMoney); Assert.Equal(100, o.RevertDebtPenaltyPercent);
        Assert.Equal(0, o.RevertDebtDailyInterestPercent); Assert.Equal(500, o.RevertDebtMaxExtraPercent); Assert.Equal(100, o.RevertDebtDayEndMinPercent);
    }

    // ---------- Thu nợ thẳng từ ví (FineTakeFromWallet, mặc định bật) ----------

    private static GuardOptions Sweep() => new() { EnableStealthRevert = true, RevertDelayMinSeconds = 20, RevertDelayMaxSeconds = 90 };   // FineTakeFromWallet mặc định bật

    [Fact]
    public void NoCu_ViCoTienSan_BiTruThangTuViTheoMucChua()
    {
        var (s, f) = Start(Sweep());
        f.Money = 100_329; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 4_000) });         // nợ cũ ghi từ lần chơi trước
        s.Seconds(3);
        Assert.Equal(96_329, f.Money);                                            // trừ đủ 4.000g từ ví
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void NoCu_ViChiVuotMucChuaMotPhan_TruPhanVuot_PhanConLaiVanLaNo()
    {
        var (s, f) = Start(Sweep());
        f.Money = 800; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 4_000) });
        s.Seconds(3);
        Assert.Equal(300, f.Money);                                               // chừa 300g
        Assert.Equal(3_500, s.Engine.GetDebt(f.Id));
        s.Seconds(10);
        Assert.Equal(300, f.Money); Assert.Equal(3_500, s.Engine.GetDebt(f.Id));  // không trừ thêm khi ví đã ở mức chừa
    }

    [Fact]
    public void NoCu_TienMoiVaoSau_CungBiTruTuViDenMucChua()
    {
        var (s, f) = Start(Sweep());
        f.Money = 300; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 1_000) });
        s.Seconds(3);
        Assert.Equal(300, f.Money);
        s.ShippingBin(f, 700); f.Money += 700; s.Seconds(3);
        Assert.Equal(300, f.Money);                                               // 700g vừa vào bị trừ hết cho nợ
        Assert.Equal(300, s.Engine.GetDebt(f.Id));
        s.ShippingBin(f, 700); f.Money += 700; s.Seconds(3);
        Assert.Equal(700, f.Money);                                               // trả nốt 300g nợ, giữ 700g
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void NoCu_ViChung_KhongBaoGioTru()
    {
        var (s, f) = Start(Sweep());
        f.SeparateWallet = false; f.Money = 50_000; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 4_000) });
        s.Seconds(10);
        Assert.Equal(50_000, f.Money);
        Assert.Equal(4_000, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void TatThuTuVi_NoChiTruTheoKhoanTienVao()
    {
        var o = Sweep(); o.FineTakeFromWallet = false;
        var (s, f) = Start(o);
        f.Money = 50_000; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 4_000) });
        s.Seconds(10);
        Assert.Equal(50_000, f.Money);                                            // tiền có sẵn không bị đụng
        Assert.Equal(4_000, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void KhongBatHuyNgamHayPhat_ThiKhongThuNo()
    {
        var o = new GuardOptions();                                               // hủy ngầm và phạt đều tắt
        var (s, f) = Start(o);
        f.Money = 50_000; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 4_000) });
        s.Seconds(10);
        Assert.Equal(50_000, f.Money);
    }

    [Fact]
    public void NguoiKhacKhongNo_KhongBiTru()
    {
        var (s, f) = Start(Sweep());
        var g = s.Join(4, "sam"); g.Money = 9_000; s.Rebase(g);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 4_000) });
        s.Seconds(5);
        Assert.Equal(9_000, g.Money);
    }

    [Fact]
    public void ThuNoTuViKhongTinhLaTienTieuHopLe_VaKhongLamViAm()
    {
        var (s, f) = Start(Sweep());
        f.Money = 500; s.Rebase(f);
        s.Engine.ImportDebts(new[] { new DebtDto(f.Id, "nhi", 100_000) });
        s.Seconds(20);
        Assert.Equal(300, f.Money);
        Assert.Empty(s.For(f, "tao-do"));
    }
}
