using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Lấp kẽ hở: quà NPC trao tận tay (sự kiện cốt truyện), ví chung, ván nhiều farmhand, và hoàn tác khi phạt nhầm.</summary>
public class GapScenarios
{
    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    // ---------- Quà NPC trao tận tay ----------

    [Fact]
    public void NpcTraoQuaTrongSuKien_KhongBiTinhLaTaoDo()
    {
        var (s, f) = Start();
        f.Place("Town", LocationKind.Outdoors);
        f.EventsSeen = 10; s.Seconds(3);
        f.EventsSeen = 11;                                                         // vừa xem một sự kiện cốt truyện
        f.Add("(O)337", "Iridium Bar", 1, 1500, -15); s.Settle();                  // NPC trao thỏi Iridium tận tay
        Assert.Empty(s.For(f, "tao-do"));
    }

    [Fact]
    public void KhongCoSuKien_ThiDoLaVanBiBat()
    {
        var (s, f) = Start();
        f.Place("Town", LocationKind.Outdoors);
        f.EventsSeen = 10; s.Seconds(3);
        f.Add("(O)337", "Iridium Bar", 1, 1500, -15); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void SuKienChiChoMotPhan_DoGiaTriLonHonVanBiBat()
    {
        var (s, f) = Start();
        f.Place("Town", LocationKind.Outdoors);
        f.EventsSeen = 10; s.Seconds(3);
        f.EventsSeen = 11;
        f.Add("(O)337", "Iridium Bar", 40, 1000, -15); s.Settle();                 // 40.000g vượt xa mức cho phép 2.500g
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void QuaSuKienHetHan_DoMoiLaVanBiBat()
    {
        var (s, f) = Start();
        f.Place("Town", LocationKind.Outdoors);
        f.EventsSeen = 10; s.Seconds(3);
        f.EventsSeen = 11; s.Seconds(200);                                         // quá 120 giây
        f.Add("(O)337", "Iridium Bar", 1, 1500, -15); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void KhongDocDuocSuKien_HanhViCu_VaTatTuyChon()
    {
        var (s, f) = Start();                                                       // EventsSeen = -1
        f.Place("Town", LocationKind.Outdoors);
        f.Add("(O)337", "Iridium Bar", 1, 1500, -15); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
        var (s2, f2) = Start(new GuardOptions { EnableEventRewardCredit = false });
        f2.Place("Town", LocationKind.Outdoors);
        f2.EventsSeen = 10; s2.Seconds(3); f2.EventsSeen = 11;
        f2.Add("(O)337", "Iridium Bar", 1, 1500, -15); s2.Settle();
        Assert.NotEmpty(s2.For(f2, "tao-do"));
    }

    [Fact]
    public void NpcTraoTienTrongSuKien_KhongBiTinhLaTaoTien()
    {
        var (s, f) = Start();
        f.EventsSeen = 10; s.Seconds(3);
        f.EventsSeen = 11; f.Money += 2_000; s.Settle();
        Assert.Empty(s.For(f, "tao-tien"));
    }

    // ---------- Ví chung ----------

    private static (Sim s, SimFarmer f, SimFarmer host) StartShared(GuardOptions? o = null)
    {
        var s = new Sim(o ?? new GuardOptions());
        var host = s.Join(1, "host"); host.SourceOnly = true; host.SeparateWallet = false;
        var f = s.Join(3, "nhi"); f.SeparateWallet = false;
        host.Money = f.Money = 5_000; s.Rebase(host); s.Rebase(f);
        s.Seconds(3);
        return (s, f, host);
    }

    private static void SetTeamMoney(SimFarmer a, SimFarmer b, int amount) { a.Money = amount; b.Money = amount; }

    [Fact]
    public void ViChung_MuaDo_KhongBiTinhLaTaoDo()
    {
        var (s, f, host) = StartShared();
        f.Place("Town", LocationKind.Outdoors);
        SetTeamMoney(f, host, 3_000);                                              // tiền chung giảm 2.000
        f.Add("(O)337", "Iridium Bar", 1, 1500, -15); s.Settle();                  // mua thỏi Iridium ở cửa hàng
        Assert.Empty(s.For(f, "tao-do"));
    }

    [Fact]
    public void ViChung_TienChungTangKhongRoNguon_CanhBaoKhongCongDiemAi()
    {
        var (s, f, host) = StartShared();
        SetTeamMoney(f, host, 55_000); s.Settle();                                 // cheat 50.000g vào ví chung
        var alert = Assert.Single(s.Engine.TakeTeamMoneyAlerts());
        Assert.Equal(50_000, alert.Gold);
        Assert.Empty(s.For(f, "tao-tien")); Assert.Empty(s.For(host, "tao-tien"));  // không biết ai nên không cộng điểm
        Assert.Equal(0, s.Score(f), 3);
    }

    [Fact]
    public void ViChung_FarmhandBanDo_TienChungTang_KhongCanhBao()
    {
        var (s, f, host) = StartShared();
        f.Place("Town", LocationKind.Outdoors);
        f.Set("(O)388", "Wood", 20, 30);                                          // túi có 20 × 30g
        s.Rebase(f); s.Seconds(2);
        f.Items.Clear();                                                           // bán hết
        SetTeamMoney(f, host, 5_000 + 20 * 30 * 2); s.Settle();
        Assert.Empty(s.Engine.TakeTeamMoneyAlerts());
    }

    [Fact]
    public void ViChung_HostBanDo_TienChungTang_KhongCanhBao()
    {
        var (s, f, host) = StartShared();
        host.Set("(O)388", "Wood", 500, 60);                                       // host có 500 × 60g
        s.Rebase(host); s.Seconds(2);
        host.Items.Clear();                                                        // host bán
        SetTeamMoney(f, host, 5_000 + 25_000); s.Settle();                         // 30.000g (60g × 500 × hệ số)
        Assert.Empty(s.Engine.TakeTeamMoneyAlerts());
    }

    [Fact]
    public void ViChung_TienGiaoHangCuoiNgay_CuaHost_KhongCanhBao()
    {
        var (s, f, host) = StartShared();
        s.ShippingBin(host, 30_000);
        s.NextDay();
        SetTeamMoney(f, host, 5_000 + 30_000); s.Settle();
        Assert.Empty(s.Engine.TakeTeamMoneyAlerts());
    }

    [Fact]
    public void ViChung_TangNhoDuoiNguong_KhongCanhBao_VaTatDuoc()
    {
        var (s, f, host) = StartShared();
        SetTeamMoney(f, host, 5_000 + 4_000); s.Settle();
        Assert.Empty(s.Engine.TakeTeamMoneyAlerts());
        var o = new GuardOptions { TeamMoneyAlertMinGold = 0 };
        var (s2, f2, h2) = StartShared(o);
        SetTeamMoney(f2, h2, 80_000); s2.Settle();
        Assert.Empty(s2.Engine.TakeTeamMoneyAlerts());
    }

    [Fact]
    public void ViRieng_KhongCoCanhBaoTienChung()
    {
        var (s, f) = Start();
        f.Money += 300_000; s.Settle();
        Assert.Empty(s.Engine.TakeTeamMoneyAlerts());                              // ví riêng: luật tiền theo từng người bắt
        Assert.NotEmpty(s.For(f, "tao-tien"));
    }

    // ---------- Ván 3 đến 4 farmhand ----------

    [Fact]
    public void BonFarmhand_HaiNguoiCheat_HaiNguoiChoiThat_ChiHaiNguoiCheatBiBat()
    {
        var o = new GuardOptions { PenaltySlowMachines = true, PenaltyMinLevel = ScoreLevel.Low };
        var s = new Sim(o);
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam"); var c = s.Join(5, "lan"); var d = s.Join(6, "tuan");
        s.Seconds(5);
        a.BuffSpeed = 10;                                                          // nhi cheat tốc độ
        b.Place("Farm", LocationKind.Outdoors); b.Money += 400_000;                 // sam cheat tiền
        c.Set("(O)388", "Wood", 50, 2); s.Rebase(c);                                // lan chơi thật: bán gỗ
        d.Place("Farm", LocationKind.Outdoors);                                     // tuấn đứng chơi
        s.Seconds(60);
        c.Items.Clear(); s.ShippingBin(c, 100); c.Money += 100; s.Settle();
        Assert.NotEmpty(s.For(a, "di-chuyen"));
        Assert.NotEmpty(s.For(b, "tao-tien"));
        Assert.Empty(s.For(c)); Assert.Empty(s.For(d));
        Assert.True(s.Engine.IsPenalized(a.Id, s.Day)); Assert.True(s.Engine.IsPenalized(b.Id, s.Day));
        Assert.False(s.Engine.IsPenalized(c.Id, s.Day)); Assert.False(s.Engine.IsPenalized(d.Id, s.Day));
    }

    [Fact]
    public void BonFarmhand_HuyTienChiTruDungNguoiCheat()
    {
        var o = new GuardOptions { EnableStealthRevert = true, RevertDelayMinSeconds = 5, RevertDelayMaxSeconds = 10 };
        var s = new Sim(o);
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam"); var c = s.Join(5, "lan"); var d = s.Join(6, "tuan");
        s.Seconds(5);
        a.Money += 200_000; s.Seconds(120);
        Assert.Equal(500, a.Money);
        Assert.Equal(500, b.Money); Assert.Equal(500, c.Money); Assert.Equal(500, d.Money);
        Assert.All(s.Reverts, r => Assert.Equal(a.Id, r.FarmerId));
    }

    [Fact]
    public void BonFarmhand_MienLuatTheoTungNguoi()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam"); var c = s.Join(5, "lan");
        s.Seconds(5);
        s.Engine.SetExemptRules(a.Id, new[] { "di-chuyen" });
        a.BuffSpeed = 10; b.BuffSpeed = 10; c.BuffSpeed = 10; s.Seconds(40);
        Assert.Empty(s.For(a, "di-chuyen"));
        Assert.NotEmpty(s.For(b, "di-chuyen")); Assert.NotEmpty(s.For(c, "di-chuyen"));
    }

    [Fact]
    public void BonFarmhand_RoiVanVaVaoLai_VanGiuDiemCu_KhongXoaDuocBangCachRoiVan()
    {
        var s = new Sim(new GuardOptions());
        var a = s.Join(3, "nhi"); var b = s.Join(4, "sam"); var c = s.Join(5, "lan");
        s.Seconds(5);
        b.BuffSpeed = 10; s.Seconds(60);
        Assert.True(s.Score(b) > 0);
        s.Leave(b);
        var b2 = s.Join(4, "sam"); s.Seconds(10);
        Assert.True(s.Score(b2) > 5);                                              // điểm giữ nguyên: cheat không xóa được điểm bằng cách thoát và vào lại
        Assert.Equal(0, s.Score(a), 3); Assert.Equal(0, s.Score(c), 3);
    }

    // ---------- Hoàn tác ----------

    [Fact]
    public void HoanTac_NhatKyChiHoanTacMotLan_VaLietKeDungDong()
    {
        var feed = new EventFeed();
        var a = feed.Add(EventSeverity.Action, EventCategory.Action, 3, "nhi", "phạt", 6, 900, null, UndoKinds.Debt, UndoPayload.Encode(("farmer", 3L), ("amount", 500)));
        feed.Add(EventSeverity.Info, EventCategory.System, 0, "", "không hoàn tác", 6, 900);
        Assert.Single(feed.Undoable());
        Assert.True(a.CanUndo);
        Assert.True(feed.MarkUndone(a.Seq));
        Assert.False(feed.MarkUndone(a.Seq));                                      // không hoàn tác hai lần
        Assert.False(a.CanUndo); Assert.Empty(feed.Undoable());
        Assert.False(feed.MarkUndone(999));
    }

    [Fact]
    public void HoanTac_DuLieuDuocGhiVaNapLai_KeCaDaHoanTac()
    {
        var feed = new EventFeed();
        var a = feed.Add(EventSeverity.Action, EventCategory.Action, 3, "nhi", "phạt", 6, 900, null, UndoKinds.Money, UndoPayload.Encode(("farmer", 3L), ("amount", 1000)));
        var b = feed.Add(EventSeverity.Action, EventCategory.Action, 3, "nhi", "phạt 2", 6, 910, null, UndoKinds.Debt, UndoPayload.Encode(("farmer", 3L), ("amount", 80)));
        feed.MarkUndone(b.Seq);
        var f2 = new EventFeed(); f2.Import(feed.Export());
        var undoable = f2.Undoable();
        Assert.Single(undoable);
        Assert.Equal(UndoKinds.Money, undoable[0].UndoKind);
        Assert.Equal(1000, UndoPayload.Int(UndoPayload.Decode(undoable[0].UndoData), "amount"));
        Assert.True(f2.FindBySeq(b.Seq)!.Undone);
    }

    [Fact]
    public void HoanTac_GopDongDiem_CongDonSoDiem()
    {
        var now = new System.DateTime(2026, 12, 21, 23, 0, 0);
        var feed = new EventFeed(500, System.TimeSpan.FromSeconds(60), () => now);
        feed.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "x", 6, 900, "k", UndoKinds.Score, UndoPayload.Encode(("farmer", 3L), ("points", 3.0)));
        now = now.AddSeconds(5);
        var e = feed.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "x", 6, 905, "k", UndoKinds.Score, UndoPayload.Encode(("farmer", 3L), ("points", 4.5)));
        Assert.Equal(2, e.Count);
        Assert.Equal(7.5, UndoPayload.Num(UndoPayload.Decode(e.UndoData), "points"), 3);
        Assert.Equal(3, UndoPayload.Long(UndoPayload.Decode(e.UndoData), "farmer"));
    }

    [Fact]
    public void HoanTac_TruLaiDiem_VaKhongXuongDuoiKhong()
    {
        var (s, f) = Start();
        f.BuffSpeed = 10; s.Seconds(40);
        double before = s.Score(f);
        Assert.True(before > 3);
        s.Engine.AdjustScore(f.Id, -3, s.Tick, s.Day);
        Assert.Equal(before - 3, s.Score(f), 1);
        s.Engine.AdjustScore(f.Id, -1000, s.Tick, s.Day);
        Assert.Equal(0, s.Score(f), 3);
    }

    [Fact]
    public void HoanTac_XoaNoTungPhan_VaSoDaTruConLai()
    {
        var s = new Sim(new GuardOptions());
        s.Engine.ImportDebts(new[] { new DebtDto(3, "nhi", 600, 600, 0) });
        Assert.Equal(500, s.Engine.ForgiveDebtAmount(3, 500));
        Assert.Equal(100, s.Engine.GetDebt(3));
        Assert.Equal(100, s.Engine.ForgiveDebtAmount(3, 500));                      // nợ chỉ còn 100: phần 400 còn lại là phần đã bị trừ (lớp mod trả tiền)
        Assert.Equal(0, s.Engine.GetDebt(3));
        Assert.Equal(0, s.Engine.ForgiveDebtAmount(3, 10));
    }

    [Fact]
    public void HoanTac_TraTien_KhongBiTinhLaTienGianLanLanNua()
    {
        var (s, f) = Start();
        f.Money -= 400; s.Seconds(3);
        s.Engine.NotifyRefund(f.Id, 5_000, s.Tick);                                // host vừa trả lại 5.000g
        f.Money += 5_000; s.Settle();
        Assert.Empty(s.For(f, "tao-tien"));
    }

    [Fact]
    public void HoanTac_GoHinhPhatLenDo()
    {
        var o = new GuardOptions { PenaltySlowMachines = true, PenaltyMinLevel = ScoreLevel.Low };
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(40);
        Assert.True(s.Engine.IsPenalized(f.Id, s.Day));
        s.Engine.ClearPenalty(f.Id);
        Assert.False(s.Engine.IsPenalized(f.Id, s.Day));
        Assert.Empty(s.Engine.PenalizedFarmers(s.Day));
    }

    [Fact]
    public void HoanTac_KhoiPhucCay_KhongBiTinhLaCayLonBatThuong()
    {
        var (s, f) = Start();
        s.Crops["Farm"] = new List<CropState> { new(10, 10, "24", 1, 0, false, false) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { new(10, 10, "24", 1, 0, false, false) }; s.Seconds(3);
        // host hoàn tác: cho cây ở giai đoạn 3, đặt mốc cho engine trước khi trạng thái đổi
        s.Engine.RebaseCrop("Farm", 10, 10, "24", 3, 0, false);
        s.Crops["Farm"] = new List<CropState> { new(10, 10, "24", 3, 0, false, false) }; s.Seconds(3);
        Assert.Empty(s.For(f, "cay-lon-nhanh"));
    }

    // ---------- Mức phạt riêng cho từng loại vi phạm ----------

    private static GuardOptions FineOn() => new() { EnableMovementFine = true, MovementFineMinLevel = ScoreLevel.Low, FineTakeFromWallet = false, MovementFineCooldownSeconds = 0 };

    private static void CropCheat(Sim s, int phaseFrom, int phaseTo)
    {
        s.Crops["Farm"] = new List<CropState> { new(10, 10, "24", phaseFrom, 0, false, false) }; s.Seconds(3);
        s.Crops["Farm"] = new List<CropState> { new(10, 10, "24", phaseTo, 0, false, false) }; s.Seconds(3);
    }

    [Fact]
    public void MucPhatMacDinh_BuffTocDo50_CayLonGiuaNgay10_CacLuatKhacBangKhong()
    {
        var o = new GuardOptions();
        Assert.Equal(50, o.FineGoldMovement); Assert.Equal(10, o.FineGoldCrop); Assert.Equal(80, o.LostCropFineGold);
        Assert.Equal(0, o.FineGoldEnergy); Assert.Equal(0, o.FineGoldFriendship); Assert.Equal(0, o.FineGoldWater);
        Assert.Equal(0, o.FineGoldTool); Assert.Equal(0, o.FineGoldProfession); Assert.Equal(0, o.FineGoldIridium);
    }

    [Fact]
    public void BuffTocDo_BiPhat50MoiLanPhatHien()
    {
        var (s, f) = Start(FineOn());
        f.BuffSpeed = 10; s.Seconds(40);
        var fines = s.Engine.TakeFines();
        Assert.NotEmpty(fines);
        Assert.All(fines, x => Assert.Equal(50, x.Amount));
        Assert.Equal(50 * fines.Count, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void CayLonGiuaNgay_BiPhat10MoiLan_CongThemPhatCayKhongThuHoiDuoc80()
    {
        var o = FineOn(); o.FineLostCrops = true; o.RevertCropGrowth = true; o.EnableStealthRevert = true; o.RevertMinLevel = ScoreLevel.Low;
        o.RevertDelayMinSeconds = 5; o.RevertDelayMaxSeconds = 5;
        var (s, f) = Start(o);
        CropCheat(s, 1, 4);
        Assert.Equal(10, s.Engine.GetDebt(f.Id));                                   // 10g cho lần phát hiện cây lớn
        s.Crops["Farm"] = new List<CropState>(); s.Seconds(60);                     // thu hoạch trước giờ hủy: cây không thu hồi được
        Assert.Equal(10 + 80, s.Engine.GetDebt(f.Id));                              // cộng thêm 80g cho cây đó
    }

    [Fact]
    public void LuatCoMucPhatBangKhong_KhongBiPhat_VaMoiLuatTinhRieng()
    {
        var o = FineOn();
        o.FineGoldEnergy = 25;
        var (s, f) = Start(o);
        f.Stamina = 270; f.UsingStaminaTool = true; s.Seconds(20);                  // năng lượng vô hạn: 25g mỗi lần
        var energy = s.Engine.TakeFines();
        Assert.NotEmpty(energy); Assert.All(energy, x => Assert.Equal(25, x.Amount));
        var (s2, f2) = Start(FineOn());
        f2.Friendship = new Dictionary<string, int> { ["Abigail"] = 500 }; s2.Seconds(3);
        f2.Friendship = new Dictionary<string, int> { ["Abigail"] = 3_000 }; s2.Seconds(3);   // thân thiết bị bắt nhưng mức phạt 0
        Assert.NotEmpty(s2.For(f2, "than-thiet"));
        Assert.Equal(0, s2.Engine.GetDebt(f2.Id));
    }

    [Fact]
    public void GioiHanVaThoiGianCho_TinhRiengTungLoai_CheatTocDoKhongChanPhatCay()
    {
        var o = FineOn(); o.MovementFineCooldownSeconds = 600; o.MovementFineMaxPerDay = 1;
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(40);                                            // phạt tốc độ một lần rồi chờ 600 giây
        int speedDebt = s.Engine.GetDebt(f.Id);
        Assert.Equal(50, speedDebt);
        CropCheat(s, 1, 4);                                                         // cây lớn vẫn bị phạt dù tốc độ đang trong thời gian chờ
        Assert.Equal(60, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void MucPhatRieng_TruNgayTuVi_VaHoanTacDuocDungSoTien()
    {
        var o = FineOn(); o.FineTakeFromWallet = true;
        var (s, f) = Start(o);
        f.Money = 2_000; s.Rebase(f);
        f.BuffSpeed = 10; s.Seconds(40);
        var fines = s.Engine.TakeFines();
        Assert.NotEmpty(fines);
        int total = fines.Sum(x => x.Amount);
        Assert.Equal(2_000 - total, f.Money);                                        // phạt trừ ngay từ ví
        Assert.Equal(0, s.Engine.GetDebt(f.Id));
    }

    [Fact]
    public void CauHinhAm_ChuanHoaVeKhong()
    {
        var o = new GuardOptions { FineGoldMovement = -5, FineGoldCrop = -1, FineGoldIridium = -9 };
        Assert.True(o.Normalize());
        Assert.Equal(0, o.FineGoldMovement); Assert.Equal(0, o.FineGoldCrop); Assert.Equal(0, o.FineGoldIridium);
    }
}
