using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using StardewValleyGuard.Tests.Simulation;
using Xunit;

namespace StardewValleyGuard.Tests;

/// <summary>Danh sách mod được phép: người cài mod hợp lệ được bỏ qua các luật liên quan, tránh bắt nhầm.</summary>
public class AllowedModsTests
{
    private static readonly Dictionary<string, List<string>> Allowed = new()
    {
        ["Pathoschild.TractorMod"] = new() { "di-chuyen", "cay" },
        ["Some.QuestMod"] = new() { "tao-tien" },
    };

    [Fact]
    public void CaiModDuocPhep_BoQuaDungCacLuatCuaMod()
    {
        var rules = RuleGroups.ExemptRulesFor(new[] { "Pathoschild.TractorMod", "Other.Mod" }, Allowed, hasSuspectMod: false);
        Assert.Contains("di-chuyen", rules); Assert.Contains("cay-lon-nhanh", rules); Assert.Contains("tuoi-nuoc", rules);
        Assert.DoesNotContain("tao-tien", rules);
    }

    [Fact]
    public void MaModKhongPhanBietHoaThuong_VaNhieuModCongLai()
    {
        var rules = RuleGroups.ExemptRulesFor(new[] { "pathoschild.tractormod", "SOME.QUESTMOD" }, Allowed, false);
        Assert.Contains("di-chuyen", rules); Assert.Contains("tao-tien", rules);
    }

    [Fact]
    public void KhongCaiModNaoTrongDanhSach_KhongMienLuatNao()
    {
        Assert.Empty(RuleGroups.ExemptRulesFor(new[] { "Other.Mod" }, Allowed, false));
    }

    [Fact]
    public void CoCongCuCheat_KhongDuocMienLuatNao()
    {
        Assert.Empty(RuleGroups.ExemptRulesFor(new[] { "Pathoschild.TractorMod", "CJBok.CheatsMenu" }, Allowed, hasSuspectMod: true));
    }

    [Fact]
    public void NhomVaMaLuatTrucTiep_VaAll()
    {
        var r1 = RuleGroups.Resolve(new[] { "tien", "nang-cap-cong-cu", "luat-tu-viet" });
        Assert.Contains("tao-tien", r1); Assert.Contains("nang-cap-cong-cu", r1); Assert.Contains("luat-tu-viet", r1);
        var all = RuleGroups.Resolve(new[] { "all" });
        foreach (var rule in new[] { "tao-tien", "tao-do", "tao-da-quy-qi", "di-chuyen", "nang-luong", "than-thiet", "cay-lon-nhanh", "tuoi-nuoc", "nang-cap-cong-cu", "nghe-sai", "ky-nang", "iridium" })
            Assert.Contains(rule, all);
    }

    [Fact]
    public void MacDinh_CoTractorModVaSVE()
    {
        var o = new GuardOptions();
        Assert.True(o.EnableAllowedMods);
        Assert.Contains("Pathoschild.TractorMod", o.AllowedMods.Keys);
        Assert.Contains("FlashShifter.StardewValleyExpandedCP", o.AllowedMods.Keys);
        Assert.Contains("tien", o.AllowedMods["FlashShifter.StardewValleyExpandedCP"]);
    }

    [Fact]
    public void SaoChepCauHinh_KhongDungChungDanhSach()
    {
        var a = new GuardOptions(); var b = new GuardOptions();
        b.AllowedMods["X.Mod"] = new() { "all" };
        a.CopyFrom(b);
        b.AllowedMods["X.Mod"].Add("tien");
        Assert.Equal(new[] { "all" }, a.AllowedMods["X.Mod"]);
    }

    // ---------- Trong engine ----------

    private static (Sim s, SimFarmer f) Start()
    {
        var s = new Sim(new GuardOptions());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    [Fact]
    public void NguoiCaiModDuocPhep_TocDoCaoKhongBiTinhDiem()
    {
        var (s, f) = Start();
        s.Engine.SetExemptRules(f.Id, RuleGroups.Resolve(new[] { "di-chuyen" }));
        f.BuffSpeed = 10; s.Walk(f, 16.5, 30);
        Assert.Empty(s.For(f, "di-chuyen"));
        Assert.Equal(0, s.Score(f), 3);
    }

    [Fact]
    public void NguoiKhongCaiMod_VanBiBat_VaMienChiTheoNguoi()
    {
        var (s, f) = Start();
        var g = s.Join(4, "sam"); s.Seconds(3);
        s.Engine.SetExemptRules(f.Id, RuleGroups.Resolve(new[] { "di-chuyen" }));
        f.BuffSpeed = 10; g.BuffSpeed = 10; s.Seconds(40);
        Assert.Empty(s.For(f, "di-chuyen"));
        Assert.NotEmpty(s.For(g, "di-chuyen"));                                   // người khác không được miễn
    }

    [Fact]
    public void MienLuatTien_ChiBoQuaTien_KhongBoQuaDo()
    {
        var (s, f) = Start();
        f.Place("FarmHouse", LocationKind.Indoors);
        s.Engine.SetExemptRules(f.Id, RuleGroups.Resolve(new[] { "tien" }));
        f.Money += 500_000; s.Settle();
        Assert.Empty(s.For(f, "tao-tien"));
        f.Add("(O)337", "Iridium Bar", 20, 1000, -15); s.Settle();
        Assert.NotEmpty(s.For(f, "tao-do"));
    }

    [Fact]
    public void XoaMien_LuatChayLai()
    {
        var (s, f) = Start();
        s.Engine.SetExemptRules(f.Id, RuleGroups.Resolve(new[] { "di-chuyen" }));
        s.Engine.SetExemptRules(f.Id, new string[0]);
        f.BuffSpeed = 10; s.Seconds(40);
        Assert.NotEmpty(s.For(f, "di-chuyen"));
    }

    [Fact]
    public void ForgetXoaMienKhiNguoiRoiVan_Khong_Hong()
    {
        var (s, f) = Start();
        s.Engine.SetExemptRules(f.Id, new[] { "di-chuyen" });
        Assert.Contains("di-chuyen", s.Engine.ExemptRules(f.Id));
        Assert.Empty(s.Engine.ExemptRules(999));
    }
}
