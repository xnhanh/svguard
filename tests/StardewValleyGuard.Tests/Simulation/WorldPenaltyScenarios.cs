using System;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Hình phạt tự nhiên lên đồ của người cheat: ai bị phạt và lúc nào (engine), và logic quyết định máy chậm, cây bỏ lớn, vật nuôi kém hơn.</summary>
public class WorldPenaltyScenarios
{
    private static GuardOptions On() => new() { PenaltySlowMachines = true, PenaltyMinLevel = ScoreLevel.Low, PenaltyDays = 2 };

    private static (Sim s, SimFarmer f) Start(GuardOptions? o = null)
    {
        var s = new Sim(o ?? On());
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    // ---------- Ai bị phạt ----------

    [Fact]
    public void MacDinhTatHet_KhongAiBiPhat()
    {
        var (s, f) = Start(new GuardOptions { PenaltyMinLevel = ScoreLevel.Low });
        f.BuffSpeed = 10; s.Seconds(120);
        Assert.False(s.Engine.IsPenalized(f.Id, s.Day));
        Assert.Empty(s.Engine.PenalizedFarmers(s.Day));
    }

    [Fact]
    public void BiBatOMucDu_DuocPhatTrongSoNgayChoPhep()
    {
        var (s, f) = Start();
        int day = s.Day;
        f.BuffSpeed = 10; s.Seconds(60); f.BuffSpeed = 0;
        Assert.True(s.Engine.IsPenalized(f.Id, day));
        Assert.True(s.Engine.IsPenalized(f.Id, day + 2));                  // còn hiệu lực hai ngày sau
        Assert.False(s.Engine.IsPenalized(f.Id, day + 3));                 // hết hạn
    }

    [Fact]
    public void ChuaToiMuc_ChuaBiPhat()
    {
        var o = On(); o.PenaltyMinLevel = ScoreLevel.VeryHigh;
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(60);
        Assert.False(s.Engine.IsPenalized(f.Id, s.Day));
    }

    [Fact]
    public void NguoiKhacKhongCheat_KhongBiPhat()
    {
        var (s, f) = Start();
        var g = s.Join(4, "sam"); s.Seconds(3);
        f.BuffSpeed = 10; s.Seconds(60);
        Assert.True(s.Engine.IsPenalized(f.Id, s.Day));
        Assert.False(s.Engine.IsPenalized(g.Id, s.Day));
        Assert.Equal(new[] { f.Id }, s.Engine.PenalizedFarmers(s.Day));
    }

    [Fact]
    public void KhongBiBatNua_ThiKhongLamMoiHanPhat()
    {
        var (s, f) = Start();
        int day = s.Day;
        f.BuffSpeed = 10; s.Seconds(40); f.BuffSpeed = 0;
        s.NextDay(); s.NextDay(); s.NextDay(); s.Seconds(60);
        Assert.False(s.Engine.IsPenalized(f.Id, s.Day));                    // đã quá hạn, không tự gia hạn
        Assert.True(s.Day > day + 2);
    }

    [Fact]
    public void CheatTiepThiGiaHan()
    {
        var (s, f) = Start();
        f.BuffSpeed = 10; s.Seconds(40);
        s.NextDay(); s.NextDay(); s.NextDay(); s.Seconds(40);               // vẫn còn cheat buff ở ngày sau
        Assert.True(s.Engine.IsPenalized(f.Id, s.Day));
    }

    // ---------- Máy chạy chậm hơn ----------

    [Fact]
    public void MayLuotMoi_BiCongThemPhanTramThoiGian()
    {
        var m = new MachineSlowdown();
        Assert.Equal(0, m.Observe("a", 0, 30));                              // máy rảnh
        Assert.Equal(60, m.Observe("a", 200, 30));                          // vừa nạp 200 phút: chậm thêm 60
        Assert.Equal(0, m.Observe("a", 250, 30));                           // bằng đúng số đã sửa (200 + 60 = 260 > 250): đang chạy, không cộng lặp
        Assert.Equal(0, m.Observe("a", 100, 30));
    }

    [Fact]
    public void MayThayLanDauGiuaChung_ChiLamMoc()
    {
        var m = new MachineSlowdown();
        Assert.Equal(0, m.Observe("a", 120, 30));
        Assert.Equal(0, m.Observe("a", 110, 30));
        Assert.Equal(0, m.Observe("a", 0, 30));
        Assert.Equal(30, m.Observe("a", 100, 30));                         // lượt mới
    }

    [Fact]
    public void MayKhongCongLapSauKhiDaSua_VaPhanTramKhong_ThiKhongDoi()
    {
        var m = new MachineSlowdown();
        m.Observe("a", 0, 50);
        int extra = m.Observe("a", 100, 50);
        Assert.Equal(50, extra);
        Assert.Equal(0, m.Observe("a", 150, 50));                           // game giữ 150 sau khi mod sửa
        var z = new MachineSlowdown(); z.Observe("b", 0, 0);
        Assert.Equal(0, z.Observe("b", 100, 0));
    }

    [Fact]
    public void MayKhongConThayThiBoMoc()
    {
        var m = new MachineSlowdown();
        m.Observe("a", 0, 30); m.EndPass();                                 // lượt quét 1: thấy máy a
        m.EndPass();                                                         // lượt quét 2: không thấy
        Assert.Equal(0, m.Observe("a", 100, 30));                            // bị coi là máy mới, chỉ làm mốc
    }

    // ---------- Cây và vật nuôi ----------

    [Fact]
    public void CayBoLon_TheoXacSuat()
    {
        var rng = new Random(1);
        Assert.All(Enumerable.Range(0, 100), _ => Assert.False(WorldPenaltyRules.CropSkipsGrowth(rng, 0)));
        Assert.All(Enumerable.Range(0, 100), _ => Assert.True(WorldPenaltyRules.CropSkipsGrowth(rng, 100)));
        int hit = Enumerable.Range(0, 2000).Count(_ => WorldPenaltyRules.CropSkipsGrowth(rng, 30));
        Assert.InRange(hit, 480, 720);                                       // khoảng 30%
    }

    [Fact]
    public void VatNuoiBiTruNhungKhongXuongDuoiKhong()
    {
        Assert.Equal((175, 475), WorldPenaltyRules.HurtAnimal(200, 500, 25));
        Assert.Equal((0, 0), WorldPenaltyRules.HurtAnimal(10, 5, 25));
        Assert.Equal((200, 500), WorldPenaltyRules.HurtAnimal(200, 500, -5));
    }

    [Fact]
    public void CauHinhVoLy_ChuanHoa()
    {
        var o = new GuardOptions { MachineSlowPercent = 9999, CropSkipChancePercent = 500, AnimalPenaltyPoints = -3, PenaltyDays = -1 };
        Assert.True(o.Normalize());
        Assert.Equal(300, o.MachineSlowPercent); Assert.Equal(100, o.CropSkipChancePercent); Assert.Equal(0, o.AnimalPenaltyPoints); Assert.Equal(0, o.PenaltyDays);
    }

    [Fact]
    public void MacDinhTungHinhPhat_DeuTat()
    {
        var o = new GuardOptions();
        Assert.False(o.PenaltySlowMachines); Assert.False(o.PenaltySlowCrops); Assert.False(o.PenaltyHurtAnimals);
        Assert.Equal(30, o.MachineSlowPercent); Assert.Equal(30, o.CropSkipChancePercent); Assert.Equal(25, o.AnimalPenaltyPoints);
        Assert.Equal(ScoreLevel.High, o.PenaltyMinLevel);
    }
}
