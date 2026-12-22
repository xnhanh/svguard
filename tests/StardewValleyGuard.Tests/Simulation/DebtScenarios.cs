using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>
/// Trừ dần nợ: người cheat tiền rồi tiêu hết trước khi host kịp hủy thì phần chưa lấy lại được thành nợ, và nợ được trừ dần vào
/// tiền vào sau này, không làm tiền âm, chỉ ví riêng, chỉ khi bật hủy ngầm.
/// </summary>
public class DebtScenarios
{
    private static GuardOptions On() => new() { EnableStealthRevert = true, RevertDelayMinSeconds = 20, RevertDelayMaxSeconds = 90, RevertDebtPercentOfGain = 100, RevertDebtKeepMoney = 0, RevertDebtPenaltyPercent = 0, FineTakeFromWallet = false };   // chế độ trừ hết, không phạt, không chừa ví (các kịch bản cũ)

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? On());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    /// <summary>Cheat 100.000g rồi tiêu 60.000g trước khi tới giờ hủy: hủy chỉ lấy lại được phần còn trong ví.</summary>
    private static void CheatThenSpend(Sim s, SimFarmer f, int cheat = 100_000, int spend = 60_000)
    {
        f.Money += cheat; s.Seconds(6);                       // đã phát hiện, việc hủy đang chờ
        f.Set("(O)24", "Parsnip Seeds", 1, 0, -74);           // (món mua không quan trọng: tiền giảm do mua)
        f.Money -= spend; s.Seconds(1);
        f.Items.Clear();
    }

    private static void WaitForRevert(Sim s) => s.Seconds(150);

    // ---------- Tạo nợ ----------

    [Fact]
    public void TieuMatTruocKhiHuy_PhanConLaiThanhNo()
    {
        var (s, f) = Start();
        CheatThenSpend(s, f);                                 // ví: 500 + 100.000 - 60.000 = 40.500
        WaitForRevert(s);
        Assert.Equal(0, f.Money);                             // hủy lấy hết 40.500 còn trong ví, không âm
        Assert.Equal(100_000 - 40_500, s.Engine.GetDebt(f.Id));
        Assert.Equal(59_500, Assert.Single(s.DebtCreated).Amount);
    }

    [Fact]
    public void HuyDuDu_KhongCoNo()
    {
        var (s, f) = Start();
        f.Money += 100_000; WaitForRevert(s);
        Assert.Equal(500, f.Money);
        Assert.Equal(0, s.Engine.GetDebt(f.Id)); Assert.Empty(s.DebtCreated);
    }

    [Fact]
    public void TieuHetSachVi_ToanBoPhanGianLanThanhNo()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);          // tiêu sạch trước giờ hủy
        Assert.Equal(100_000, s.Engine.GetDebt(f.Id));
    }

    // ---------- Trừ dần ----------

    [Fact]
    public void TienVaoSauNay_BiTruDanVaoNo_KhongBaoGioAm()
    {
        var (s, f) = Start();
        CheatThenSpend(s, f); WaitForRevert(s);                // nợ 59.500, ví 0
        f.Money += 1_400; s.Seconds(3);                        // bán đồ hợp lệ: bị trừ vào nợ
        Assert.Equal(0, f.Money);
        Assert.Equal(58_100, s.Engine.GetDebt(f.Id));
        f.Money += 20_000; s.Seconds(3);
        Assert.Equal(0, f.Money); Assert.Equal(38_100, s.Engine.GetDebt(f.Id));
        Assert.All(s.DebtPaid, p => Assert.True(p.Paid > 0));
    }

    [Fact]
    public void TraHetNo_TienDuConLaiThuocVeNguoiChoi()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);          // nợ 100.000, ví 0
        f.Money += 70_000; s.Seconds(3); Assert.Equal(30_000, s.Engine.GetDebt(f.Id));
        f.Money += 50_000; s.Seconds(3);                                          // trả nốt 30.000, còn dư 20.000
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
        Assert.Equal(20_000, f.Money);
        f.Money += 5_000; s.Seconds(3);
        Assert.Equal(25_000, f.Money);                                            // hết nợ: không trừ nữa
    }

    [Fact]
    public void MuaDoKhiConNo_KhongThanhNguonHopLeChoLanCheatSau()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors);
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);          // nợ 100.000
        f.Money += 10_000; s.Seconds(3);                                          // bị trừ hết vào nợ
        f.Add("(O)337", "Iridium Bar", 20, 1000, -15); s.Settle();                // ngay sau đó cheat đồ trị giá bằng khoản vừa bị trừ
        Assert.NotEmpty(s.For(f, "tao-do"));                                      // vẫn bị bắt: khoản trừ nợ không phải tiền tiêu
    }

    [Fact]
    public void TiLeTruNo_CauHinhDuoc()
    {
        var o = On(); o.RevertDebtPercentOfGain = 50;
        var (s, f) = Start(o);
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);
        f.Money += 10_000; s.Seconds(3);
        Assert.Equal(5_000, f.Money);                                             // chỉ trừ một nửa mỗi khoản tiền vào
        Assert.Equal(95_000, s.Engine.GetDebt(f.Id));
    }

    // ---------- Ràng buộc ----------

    [Fact]
    public void ViChung_NoDongBangKhongTruTien()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);          // nợ 100.000 (ví riêng)
        f.SeparateWallet = false; s.Rebase(f);                                    // host đổi sang ví chung
        f.Money += 30_000; s.Seconds(3);
        Assert.Equal(30_000, f.Money);                                            // không trừ gì ở ví chung
        Assert.Equal(100_000, s.Engine.GetDebt(f.Id));                            // nợ vẫn giữ, chờ ván trở lại ví riêng
        Assert.Empty(s.DebtPaid);
    }

    [Fact]
    public void TatHuyNgam_KhongCoNoVaKhongTruTien()
    {
        var (s, f) = Start(new GuardOptions());
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);
        Assert.Equal(0, s.Engine.GetDebt(f.Id)); Assert.Empty(s.DebtCreated);
        f.Money += 10_000; s.Seconds(3);
        Assert.Equal(10_000, f.Money);
    }

    [Fact]
    public void TatTruDan_VanHuyNhungKhongGhiNo()
    {
        var o = On(); o.EnableRevertDebt = false;
        var (s, f) = Start(o);
        CheatThenSpend(s, f); WaitForRevert(s);
        Assert.Equal(0, f.Money); Assert.Equal(0, s.Engine.GetDebt(f.Id));
        f.Money += 10_000; s.Seconds(3);
        Assert.Equal(10_000, f.Money);
    }

    [Fact]
    public void ChiNguoiGianLanBiNo_NguoiChoiKhacKhongBiTru()
    {
        var s = new Sim(On());
        var cheat = s.Join(3, "nhi"); var good = s.Join(4, "huy"); s.Seconds(5);
        cheat.Money += 100_000; s.Seconds(6); cheat.Money = 0; WaitForRevert(s);
        good.Money += 8_000; cheat.Money += 8_000; s.Seconds(3);
        Assert.Equal(8_500, good.Money);                                          // người chơi bình thường không bị trừ
        Assert.Equal(0, s.Engine.GetDebt(good.Id));
        Assert.Equal(0, cheat.Money);                                             // người cheat bị trừ vào nợ
    }

    [Fact]
    public void NguoiChoiRoiMangRoiVaoLai_NoVanCon()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);
        s.Leave(f); s.Seconds(10);
        s.Farmers[f.Id] = f; s.Frames(1);
        Assert.Equal(100_000, s.Engine.GetDebt(f.Id));
        f.Money += 40_000; s.Seconds(3);
        Assert.Equal(60_000, s.Engine.GetDebt(f.Id));
        Assert.Equal(0, f.Money);
    }

    // ---------- Giữ qua lần tắt game, host tha nợ ----------

    [Fact]
    public void GhiNoRaFile_MoLaiGame_VanTruTiep()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);
        var saved = s.Engine.ExportDebts();
        Assert.Equal(100_000, Assert.Single(saved).Amount);

        var s2 = new Sim(On());                                                   // mở lại game
        var f2 = s2.Join(3, "nhi"); s2.Seconds(3);
        s2.Engine.ImportDebts(saved);
        f2.Money += 25_000; s2.Seconds(3);
        Assert.Equal(500, f2.Money); Assert.Equal(75_000, s2.Engine.GetDebt(f2.Id));    // 500 là số dư sẵn có: chỉ khoản tiền vào mới bị trừ
    }

    [Fact]
    public void HostThaNo_KhongTruNua()
    {
        var (s, f) = Start();
        f.Money += 100_000; s.Seconds(6); f.Money = 0; WaitForRevert(s);
        Assert.Equal(100_000, s.Engine.ForgiveDebt(f.Id));
        f.Money += 10_000; s.Seconds(3);
        Assert.Equal(10_000, f.Money); Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }
}
