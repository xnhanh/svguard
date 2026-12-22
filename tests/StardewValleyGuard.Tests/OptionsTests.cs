using System.Collections.Generic;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

public class OptionsTests
{
    [Fact]
    public void CopyFrom_DatLaiVeMacDinh_GiuNguyenDoiTuongDich()
    {
        var live = new GuardOptions();
        var sameRef = live;                                   // engine/sổ cái giữ tham chiếu này
        live.EnableQiGemRule = false;
        live.LowThreshold = 99;
        live.QiGemLootAllowanceLocationPrefixes.Add("Farm");
        live.ItemWeightOverrides["(O)72"] = 9;

        live.CopyFrom(new GuardOptions());

        Assert.Same(sameRef, live);
        Assert.True(live.EnableQiGemRule);
        Assert.Equal(new GuardOptions().LowThreshold, live.LowThreshold);
        Assert.Equal(new List<string> { "UndergroundMine" }, live.QiGemLootAllowanceLocationPrefixes);
        Assert.False(live.ItemWeightOverrides.ContainsKey("(O)72"));
    }

    [Fact]
    public void CopyFrom_KhongDungChungDanhSachVoiNguon()
    {
        var src = new GuardOptions();
        var dst = new GuardOptions();
        dst.CopyFrom(src);
        dst.QiGemLootAllowanceLocationPrefixes.Add("Farm");
        Assert.DoesNotContain("Farm", src.QiGemLootAllowanceLocationPrefixes);
    }

    [Fact]
    public void CopyFrom_ChepDuMoiTuyChon()
    {
        var src = new GuardOptions
        {
            GraceTicks = 7, QiGemLootAllowanceMinesOnly = false, GatherAllowanceByLocation = false, QiGemPointsPerGem = 2.5,
            EnableMoneyCreationRule = false, MineralFullWeightMinUnitValue = 321,
        };
        var dst = new GuardOptions();
        dst.CopyFrom(src);
        Assert.Equal(7, dst.GraceTicks);
        Assert.False(dst.QiGemLootAllowanceMinesOnly);
        Assert.False(dst.GatherAllowanceByLocation);
        Assert.Equal(2.5, dst.QiGemPointsPerGem);
        Assert.False(dst.EnableMoneyCreationRule);
        Assert.Equal(321, dst.MineralFullWeightMinUnitValue);
    }

    [Fact]
    public void Normalize_MacDinhKhongDoiGi()
    {
        Assert.False(new GuardOptions().Normalize());
    }

    [Fact]
    public void Normalize_SuaSoAmVaNguongKhongTangDan()
    {
        var o = new GuardOptions
        {
            GraceTicks = 0, QiGemPointsPerGem = -1, HalfLifeSeconds = 0,
            LowThreshold = 50, MediumThreshold = 10, HighThreshold = 5, VeryHighThreshold = 1,
        };
        Assert.True(o.Normalize());
        Assert.Equal(1, o.GraceTicks);
        Assert.Equal(0, o.QiGemPointsPerGem);
        Assert.Equal(1, o.HalfLifeSeconds);
        Assert.True(o.LowThreshold <= o.MediumThreshold && o.MediumThreshold <= o.HighThreshold && o.HighThreshold <= o.VeryHighThreshold);
    }

    [Fact]
    public void Normalize_DanhSachNullTrongConfigHongKhongLamSap()
    {
        var o = new GuardOptions { QiGemLootAllowanceLocationPrefixes = null!, ItemWeightOverrides = null! };
        o.Normalize();
        Assert.NotNull(o.QiGemLootAllowanceLocationPrefixes);
        Assert.NotNull(o.ItemWeightOverrides);
    }

    [Fact]
    public void ThayDoiTuyChonSongKhiEngineDangChay_CoHieuLucNgay()
    {
        // Menu sửa thẳng đối tượng GuardOptions mà engine giữ: tắt công tắc địa điểm thì hạn mức áp mọi nơi ngay.
        var o = new GuardOptions();
        var engine = new GuardEngine(o);
        PlayerSample S(long t, int wood) => new()
        {
            FarmerId = 1, Name = "a", Tick = t, GameDay = 1, TimeOfDay = 900, Money = 0, Location = "FarmHouse",
            LocationKind = LocationKind.Indoors,
            Items = wood == 0 ? new Dictionary<string, ItemStack>()
                : new Dictionary<string, ItemStack> { ["(O)388"] = new ItemStack { Id = "(O)388", Name = "Wood", Count = wood, TotalValue = wood * 2L, Category = -16 } },
        };
        var found = new List<Finding>();
        engine.BeginRound(new WorldSample(), 0); engine.Observe(S(0, 0));
        o.GatherAllowanceByLocation = false;                  // người chơi bấm Lưu trong menu
        engine.BeginRound(new WorldSample(), 30); engine.Observe(S(30, 20));
        for (int t = 60; t <= 400; t += 30) { engine.BeginRound(new WorldSample(), t); found.AddRange(engine.Observe(S(t, 20)).Findings); }
        Assert.Empty(found);                                   // hạn mức thu thập đã áp trong nhà
    }
}

public class MenuHelpersTests
{
    [Fact]
    public void Nudge_TangGiamTheoBuoc_GiuTrongKhoang()
    {
        Assert.Equal(0.6, MenuHelpers.Nudge(0.5, +1, 0.1, 0, 10, false), 4);
        Assert.Equal(0, MenuHelpers.Nudge(0.05, -1, 0.1, 0, 10, false));          // không xuống dưới min
        Assert.Equal(10, MenuHelpers.Nudge(9.5, +1, 0.1, 0, 10, true));           // không vượt max
        Assert.Equal(15, MenuHelpers.Nudge(5, +1, 1, 0, 100, true));              // bước lớn gấp 10
    }

    [Fact]
    public void Nudge_CongBaLanBuoc01_KhongTichLuySaiSo()
    {
        double v = 0;
        for (int i = 0; i < 3; i++) v = MenuHelpers.Nudge(v, +1, 0.1, 0, 5, false);
        Assert.Equal(0.3, v);
    }

    [Fact]
    public void NextIndex_QuayVong_CaHaiChieu()
    {
        Assert.Equal(1, MenuHelpers.NextIndex(3, 0, +1));
        Assert.Equal(0, MenuHelpers.NextIndex(3, 2, +1));
        Assert.Equal(2, MenuHelpers.NextIndex(3, 0, -1));
        Assert.Equal(1, MenuHelpers.NextIndex(3, -1, +1));                         // giá trị không có trong danh sách: tính từ đầu
        Assert.Equal(0, MenuHelpers.NextIndex(0, 0, +1));
    }

    [Theory]
    [InlineData("Chỉ báo cáo", "Chi bao cao")]
    [InlineData("Đá quý của Qi", "Da quy cua Qi")]
    [InlineData("Óc chó vàng", "Oc cho vang")]
    [InlineData("Tắt", "Tat")]
    [InlineData("ASCII giữ nguyên 123", "ASCII giu nguyen 123")]
    public void StripDiacritics_BoDauTiengViet(string input, string expected) =>
        Assert.Equal(expected, MenuHelpers.StripDiacritics(input));
}

public class ModSuspicionTests
{
    private static List<PeerMod> Find(params PeerMod[] mods) =>
        ModSuspicion.Find(mods, ModSuspicion.DefaultIds, ModSuspicion.DefaultNameParts);

    [Fact]
    public void NhanRaCjb_TheoId_KhongPhanBietHoaThuong() =>
        Assert.Single(Find(new PeerMod("cjbok.cheatsmenu", "Mod lạ tên khác", "1.0")));

    [Fact]
    public void NhanRaTheoTenMod() =>
        Assert.Single(Find(new PeerMod(null, "Super Cheat Tool", "1")));

    [Fact]
    public void ModBinhThuong_KhongBiNhanNham()
    {
        var found = Find(
            new PeerMod("Pathoschild.ContentPatcher", "Content Patcher", "2"),
            new PeerMod("spacechase0.GenericModConfigMenu", "Generic Mod Config Menu", "1"),
            new PeerMod("Pathoschild.SmartBuilding", "Smart Building", "1"),
            new PeerMod("Nhanh.StardewValleyGuard", "Stardew Valley Guard", "0.1"));
        Assert.Empty(found);
    }

    [Fact]
    public void DanhSachTuyChinhGhiDeMacDinh()
    {
        var mods = new[] { new PeerMod("My.Trainer", "Trainer", "1"), new PeerMod("CJBok.CheatsMenu", "CJB Cheats Menu", "1") };
        var found = ModSuspicion.Find(mods, new[] { "My.Trainer" }, new string[0]);
        Assert.Equal("My.Trainer", Assert.Single(found).Id);
    }
}
