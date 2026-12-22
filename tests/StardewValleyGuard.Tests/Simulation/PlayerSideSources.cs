using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

public class MailRewardsTests
{
    [Fact]
    public void ThuCoTienKhoangNgauNhien_LayCanTren()
    {
        var r = MailRewards.Parse("Chào bạn,^Đây là chút quà.%item money 250 501 %%");
        Assert.Equal(501, r.Gold); Assert.Empty(r.Items);
    }

    [Fact]
    public void ThuCoMotMon_KhongGhiSoLuong_LaMotCai()
    {
        var r = MailRewards.Parse("Quà %item id 74 %% hết");
        Assert.Equal(("(O)74", 1), Assert.Single(r.Items));
    }

    [Fact]
    public void ThuCoNhieuLuaChon_LiệtKeHet_VaCoTienTo()
    {
        var r = MailRewards.Parse("%item id 395 5 (O)253 3 %%");
        Assert.Equal(new[] { ("(O)395", 5), ("(O)253", 3) }, r.Items.ToArray());
    }

    [Fact]
    public void ThuCoDungCuDoVatLonVaNoiThat()
    {
        var r = MailRewards.Parse("%item tools Axe Hoe Can Scythe %% %item bigobject 21 %% %item furniture 1226 %%");
        Assert.Equal(new[] { "(T)Axe", "(T)Hoe", "(T)WateringCan", "(W)47", "(BC)21", "(F)1226" }, r.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public void ThuChiCoCongThucHoacChuDeTroChuyen_KhongCoPhanThuong()
    {
        Assert.True(MailRewards.Parse("Công thức mới %item cookingRecipe %% và %item conversationTopic Foo 3 %%").IsEmpty);
        Assert.True(MailRewards.Parse("Thư thường").IsEmpty);
        Assert.True(MailRewards.Parse(null).IsEmpty);
        Assert.True(MailRewards.Parse("hỏng %item id 74 không có kết thúc").IsEmpty);
    }

    [Fact]
    public void ThuCoNhieuLenh_CongDon()
    {
        var r = MailRewards.Parse("%item money 100 200 %% x %item id 74 %% y %item money 50 %%");
        Assert.Equal(250, r.Gold); Assert.Single(r.Items);
    }
}

/// <summary>Nguồn sinh ra trên máy người chơi: nhiệm vụ thường, thư, rương kho báu câu cá, hộp bí ẩn.</summary>
public class PlayerSideSourceScenarios
{
    private static (Sim s, SimFarmer f) Start()
    {
        var s = new Sim(); var f = s.Join(3, "nhi"); s.Seconds(5); return (s, f);
    }

    private static void Clean(Sim s, SimFarmer f)
    {
        var bad = s.For(f);
        Assert.True(bad.Count == 0, "Bị cộng điểm: " + string.Join(" | ", bad.Select(x => $"[{x.RuleId}] +{x.Points:0.0} {x.Summary}")));
        Assert.Equal(ScoreLevel.None, s.Level(f));
    }

    // ---------- Phải không bị bắt nhầm ----------

    [Fact]
    public void TienThuongNhiemVuThuong_HelpWanted_1000g()
    {
        var (s, f) = Start(); s.QuestMoney(f, 1000); f.Money += 1000; s.Settle(); Clean(s, f);
    }

    [Fact]
    public void TienThuongNhiemVuTrucTiepVaDonDacBietCungNgay()
    {
        var (s, f) = Start();
        s.QuestMoney(f, 300); f.Money += 300; s.Seconds(5);
        s.QuestMoney(f, 600); f.Money += 600; s.Seconds(5);
        s.OrderMoney(f, 4000); f.Money += 4000; s.Settle(); Clean(s, f);
    }

    [Fact]
    public void MoThuCoTienVaDo_NhanDoSauMotLuc()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Mail(f, "Chúc mừng sinh nhật!%item money 250 251 %%%item id 74 %%");
        f.Money += 250; s.Seconds(3);
        s.Seconds(40);                                                      // đọc thư lâu rồi mới bấm lấy đồ
        f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); s.Settle(); Clean(s, f);
    }

    [Fact]
    public void ThuTangDungCuVaDoVatLon()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Mail(f, "%item tools Axe Pickaxe %%%item bigobject 21 %%");
        f.Add("(T)Axe", "Axe", 1, 2000, -99); f.Add("(T)Pickaxe", "Pickaxe", 1, 2000, -99); f.Add("(BC)21", "Crystalarium", 1, 1500, 0); s.Settle(); Clean(s, f);
    }

    [Fact]
    public void RuongKhoBauCauCa_KimCuongVaThoiIridium()
    {
        var (s, f) = Start(); f.Place("Beach", LocationKind.Outdoors); s.Frames(1);
        s.FishingTreasure(f); s.Seconds(8);                                 // chờ chuyển động mở rương
        f.Add("(O)72", "Diamond", 1, 750, -2); f.Add("(O)337", "Iridium Bar", 3, 1000, -15); f.Add("(O)774", "Wild Bait", 10, 5, -21); s.Settle(); Clean(s, f);
    }

    [Fact]
    public void RuongKhoBauCauCa_MoThamGiaoLuc_LayDoTrongHanChoRong()
    {
        var (s, f) = Start(); f.Place("Beach", LocationKind.Outdoors); s.Frames(1);
        s.FishingTreasure(f); s.Seconds(50);                                // người chơi để rương mở một lúc rồi mới lấy
        f.Add("(O)797", "Pearl", 1, 2500, 0); s.Settle(); Clean(s, f);
    }

    [Fact]
    public void MoHopBiAn_RaMagicRockCandy_VaNhieuMonRe()
    {
        var (s, f) = Start(); f.Place("Farm", LocationKind.Outdoors);
        f.Set("(O)MysteryBox", "Mystery Box", 3, 0, 0, geode: true); s.Rebase(f);
        f.Remove("(O)MysteryBox", 1); s.Seconds(2); f.Add("(O)279", "Magic Rock Candy", 1, 5000, -7); s.Seconds(5);
        f.Remove("(O)MysteryBox", 1); s.Seconds(2); f.Add("(O)369", "Quality Fertilizer", 10, 10, -19); s.Seconds(5);
        f.Remove("(O)MysteryBox", 1); s.Seconds(2); f.Add("(O)166", "Treasure Chest", 1, 5000, 0); s.Settle(); Clean(s, f);
    }

    // ---------- Đối chứng: thiếu nguồn thì phải bị bắt ----------

    [Fact]
    public void TienThuongNhiemVuKhongCoNguon_BiBat()
    {
        var (s, f) = Start(); f.Money += 1000; s.Settle();
        Assert.NotEmpty(s.For(f, "tao-tien"));
    }

    [Fact]
    public void ThuKhongCoDoDinhKem_NhungDoXuatHien_BiBat()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Mail(f, "Thư chào hỏi, không có quà"); f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void ThuTangMonNay_ChiCuuDuocMonDo_MonKhacBiBat()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Mail(f, "%item id 74 %%");
        f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); f.Add("(O)72", "Diamond", 5, 750, -2); s.Settle();
        Assert.Contains("Diamond", s.For(f, "tao-do").Single().Summary);
    }

    [Fact]
    public void ThuQuaHanChoSauKhiMo_BiBat()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Mail(f, "%item id 74 %%"); s.Seconds(300);                        // quá 3 phút
        f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void KhongCoRuongKhoBau_DoXuatHienKhiDangCauCa_BiBat()
    {
        var (s, f) = Start(); f.Place("Beach", LocationKind.Indoors);
        s.Frames(1);
        f.Add("(O)337", "Iridium Bar", 40, 1000, -15); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void RuongKhoBauChiCuuTrongGioiHan_CheatNhieuHonVanBiBat()
    {
        var (s, f) = Start(); f.Place("Beach", LocationKind.Indoors); s.Frames(1);
        s.FishingTreasure(f); f.Add("(O)337", "Iridium Bar", 200, 1000, -15); s.Settle();     // 200.000g trong một rương: vượt xa mức 9.000g
        Assert.NotEmpty(s.For(f, "tao-do"));
        Assert.True(s.Peak(f) >= ScoreLevel.High);
    }

    [Fact]
    public void HopBiAnKhongMat_KhongCoNguon_BiBat()
    {
        var (s, f) = Start(); f.Place("Farm", LocationKind.Outdoors); s.Frames(1);
        f.Add("(O)279", "Magic Rock Candy", 4, 5000, -7); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }
}
