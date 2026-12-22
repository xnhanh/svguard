using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

/// <summary>Chuỗi trạng thái dựng sẵn mô phỏng các kịch bản kiểm thử M1 trong bản thiết kế.</summary>
public class LedgerTests
{
    private const long Bob = 2;
    private const int Step = 30;

    private static ItemStack Stack(string id, string name, int count, double unit, int category = -999) =>
        new() { Id = id, Name = name, Count = count, TotalValue = (long)(unit * count), Category = category };

    private static PlayerSample Sample(long tick, int money, string loc = "Farm", int day = 5, bool separate = true, params ItemStack[] items) =>
        new()
        {
            FarmerId = Bob, Name = "Bob", Tick = tick, GameDay = day, TimeOfDay = 900, SeparateWallet = separate,
            Money = money, Location = loc, Items = items.ToDictionary(i => i.Id),
        };

    private static List<Finding> Run(GuardEngine engine, IEnumerable<(PlayerSample p, WorldSample? w)> frames, int extraIdleFrames = 8)
    {
        var all = new List<Finding>();
        PlayerSample? last = null;
        foreach (var (p, w) in frames)
        {
            engine.BeginRound(w ?? new WorldSample(), p.Tick);
            all.AddRange(engine.Observe(p).Findings);
            last = p;
        }
        // Chạy thêm các vòng chụp không đổi để các khoản quá hạn chờ được tính điểm.
        for (int i = 1; i <= extraIdleFrames && last != null; i++)
        {
            var p = Sample(last.Tick + i * Step, last.Money, last.Location, last.GameDay, last.SeparateWallet, last.Items.Values.ToArray());
            engine.BeginRound(new WorldSample(), p.Tick);
            all.AddRange(engine.Observe(p).Findings);
        }
        return all;
    }

    private static WorldSample WorldWith(string loc, params (string id, int count)[] chest)
    {
        var w = new WorldSample();
        var li = new LocationItems();
        foreach (var (id, c) in chest) li.Containers[id] = c;
        w.Locations[loc] = li;
        return w;
    }

    [Fact]
    public void BanDoBinhThuong_KhongBiBat()
    {
        var engine = new GuardEngine(new GuardOptions());
        var parsnip = Stack("(O)24", "Parsnip", 10, 35);
        var f = Run(engine, new[]
        {
            (Sample(0, 500, items: parsnip), (WorldSample?)null),
            (Sample(Step, 850, items: Stack("(O)24", "Parsnip", 0, 35)), null),
        });
        Assert.Empty(f);
    }

    [Fact]
    public void TaoTienLonBangMenuCheat_BiBatMucRatCao()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 500), (WorldSample?)null),
            (Sample(Step, 100_500), null),
        });
        Assert.Single(f);
        Assert.Equal("tao-tien", f[0].RuleId);
        Assert.Equal(ScoreLevel.VeryHigh, engine.Scorer.GetLevel(Bob, 600, 5));
    }

    [Fact]
    public void TaoTienNhieuLanNho_CongDonVanBiBat()
    {
        var engine = new GuardEngine(new GuardOptions());
        var frames = new List<(PlayerSample, WorldSample?)> { (Sample(0, 0), null) };
        int money = 0;
        // 100 lần +1000g, mỗi lần một vòng chụp; mỗi lần riêng lẻ chỉ 2 điểm.
        for (int i = 1; i <= 100; i++)
        {
            money += 1000;
            frames.Add((Sample(i * Step, money), null));
        }
        var f = Run(engine, frames);
        Assert.True(f.Count >= 90);
        Assert.True(f.All(x => x.Points <= 2.01));
        Assert.True(engine.Scorer.GetLevel(Bob, 100 * Step + 300, 5) >= ScoreLevel.High);
    }

    [Fact]
    public void TaoDoBangMenuCheat_BiBat()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 100), (WorldSample?)null),
            (Sample(Step, 100, items: Stack("(O)337", "Iridium Bar", 999, 1500, -15)), null),
        });
        Assert.Single(f);
        Assert.Equal("tao-do", f[0].RuleId);
        Assert.Equal(ScoreLevel.VeryHigh, engine.Scorer.GetLevel(Bob, 600, 5));
    }

    [Fact]
    public void LayCaChongDoTuRuong_KhongBiBatNham()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 100), (WorldSample?)WorldWith("Farm", ("(O)337", 999))),
            (Sample(Step, 100, items: Stack("(O)337", "Iridium Bar", 999, 1500, -15)), WorldWith("Farm", ("(O)337", 0))),
        });
        Assert.Empty(f);
    }

    [Fact]
    public void LayDoTuRuongNhungCheatThemMotChong_ChiBatPhanThua()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 100), (WorldSample?)WorldWith("Farm", ("(O)337", 10))),
            (Sample(Step, 100, items: Stack("(O)337", "Iridium Bar", 500, 1500, -15)), WorldWith("Farm", ("(O)337", 0))),
        });
        var item = Assert.Single(f);
        Assert.Contains("490", item.Summary);
    }

    [Fact]
    public void MuaDoOCuaHang_KhongBiBat()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 1000), (WorldSample?)null),
            (Sample(Step, 700, items: Stack("(O)472", "Parsnip Seeds", 10, 10, -74)), null),
        });
        Assert.Empty(f);
    }

    [Fact]
    public void DoMatTruocTienDenSau_VanGhepDuocNhoDoTre()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 500, items: Stack("(O)24", "Parsnip", 20, 35)), (WorldSample?)null),
            (Sample(Step, 500), null),              // đồ đã mất, tiền chưa về
            (Sample(Step * 2, 1200), null),         // tiền đến sau một vòng chụp
        });
        Assert.Empty(f);
    }

    [Fact]
    public void TienDenTruocDoMatSau_VanGhepDuocNhoDoTre()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 500, items: Stack("(O)24", "Parsnip", 20, 35)), (WorldSample?)null),
            (Sample(Step, 1200, items: Stack("(O)24", "Parsnip", 20, 35)), null), // tiền về trước
            (Sample(Step * 2, 1200), null),                                      // đồ mất sau
        });
        Assert.Empty(f);
    }

    [Fact]
    public void TienGiaoHangDauNgay_DuocGhepVoiThungGiaoHang()
    {
        var engine = new GuardEngine(new GuardOptions());
        engine.NotifyShippingPayout(Bob, 4000);
        var f = Run(engine, new[]
        {
            (Sample(0, 500), (WorldSample?)null),
            (Sample(Step, 4500), null),
        });
        Assert.Empty(f);
    }

    [Fact]
    public void TienGiaoHangVuotGiaTriThung_PhanThuaBiBat()
    {
        var engine = new GuardEngine(new GuardOptions());
        engine.NotifyShippingPayout(Bob, 4000);
        var f = Run(engine, new[]
        {
            (Sample(0, 500), (WorldSample?)null),
            (Sample(Step, 54_500), null),
        });
        Assert.Single(f);
        Assert.True(f[0].Points > 90);
    }

    [Fact]
    public void ViChung_LuatTienKhongApDung()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 500, separate: false), (WorldSample?)null),
            (Sample(Step, 900_500, separate: false), null),
        });
        Assert.Empty(f);
        Assert.True(engine.IsMoneyRuleSkipped(Bob));
    }

    [Fact]
    public void NongSanSoLuongNho_NangHeSoThap()
    {
        var o = new GuardOptions();
        var engine = new GuardEngine(o);
        var f = Run(engine, new[]
        {
            (Sample(0, 100), (WorldSample?)null),
            (Sample(Step, 100, items: Stack("(O)254", "Melon", 12, 250, -79)), null),
        });
        var item = Assert.Single(f);
        Assert.True(item.Points < 2.0); // phần vượt hạn mức thu thập vẫn chịu hệ số thấp 0,15
    }

    [Fact]
    public void TiLeTheoGiaTri_PrismaticShardNangHonGoDa()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 100), (WorldSample?)null),
            (Sample(Step, 100, items: Stack("(O)388", "Wood", 100, 2, -16)), null),
        });
        Assert.Empty(f); // gỗ nằm trong hạn mức thu thập
        double wood = 0;

        var engine2 = new GuardEngine(new GuardOptions());
        var f2 = Run(engine2, new[]
        {
            (Sample(0, 100), (WorldSample?)null),
            (Sample(Step, 100, items: Stack("(O)74", "Prismatic Shard", 2, 2000, -2)), null),
        });
        Assert.True(f2.Single().Points > wood + 5); // đồ hiếm không được coi là thu thập
    }

    [Fact]
    public void DiemGiamDanTheoThoiGian()
    {
        var o = new GuardOptions();
        var scorer = new Scorer(o);
        scorer.Add(new Finding { FarmerId = 1, Tick = 0, GameDay = 1, Points = 40 });
        double after = scorer.GetScore(1, (long)(o.HalfLifeSeconds * 60), 1);
        Assert.InRange(after, 19.9, 20.1);
    }

    [Fact]
    public void BaoMotLanMoiMucVaBaoLaiSauKhiGiamDiem()
    {
        var o = new GuardOptions();
        var scorer = new Scorer(o);
        Assert.Equal(ScoreLevel.Medium, scorer.Add(new Finding { FarmerId = 1, Tick = 0, GameDay = 1, Points = 20 }));
        Assert.Null(scorer.Add(new Finding { FarmerId = 1, Tick = 10, GameDay = 1, Points = 1 }));
        Assert.Equal(ScoreLevel.High, scorer.Add(new Finding { FarmerId = 1, Tick = 20, GameDay = 1, Points = 25 }));
        // Sau 3 nửa đời, điểm rơi xuống dưới ngưỡng, rồi tăng lại thì báo lại.
        long later = (long)(o.HalfLifeSeconds * 60 * 6);
        scorer.Refresh(later, 9);
        Assert.Equal(ScoreLevel.Medium, scorer.Add(new Finding { FarmerId = 1, Tick = later + 1, GameDay = 9, Points = 16 }));
    }

    [Fact]
    public void DoiSangViRiengGiuaVan_CoVaLuatTienTuBatLai()
    {
        var engine = new GuardEngine(new GuardOptions());
        Run(engine, new[]
        {
            (Sample(0, 500, separate: false), (WorldSample?)null),
            (Sample(Step, 500, separate: false), null),
        }, extraIdleFrames: 0);
        Assert.True(engine.IsMoneyRuleSkipped(Bob));

        // Đổi ví đêm đó: tiền nhảy từ số chung sang số riêng, không được tính là gian lận.
        var f = Run(engine, new[]
        {
            (Sample(Step * 2, 3031, separate: true), (WorldSample?)null),
            (Sample(Step * 3, 3031, separate: true), null),
        });
        Assert.False(engine.IsMoneyRuleSkipped(Bob));
        Assert.Empty(f);

        // Sau khi đổi, tạo tiền lại bị bắt.
        var f2 = Run(engine, new[] { (Sample(Step * 20, 103_031, separate: true), (WorldSample?)null) });
        Assert.Single(f2);
    }

    [Fact]
    public void ChatCayDapDa_KhongBiBatNham()
    {
        var engine = new GuardEngine(new GuardOptions());
        var frames = new List<(PlayerSample, WorldSample?)> { (Sample(0, 100), null) };
        // Mỗi lần chụp nhận thêm: gỗ, đá, nhựa cây, than đá (giá trị thấp, như log thực tế).
        int wood = 0, stone = 0, sap = 0, coal = 0;
        for (int i = 1; i <= 20; i++)
        {
            wood += 6; stone += 3; sap += 2; coal += 1;
            frames.Add((Sample(i * Step, 100, items: new[]
            {
                Stack("(O)388", "Gỗ", wood, 2, -16), Stack("(O)390", "Đá", stone, 2, -16),
                Stack("(O)92", "Nhựa cây", sap, 2, -16), Stack("(O)382", "Than đá", coal, 15, -15),
            }), null));
        }
        Assert.Empty(Run(engine, frames));
    }

    [Fact]
    public void NguonThuThap_KhongChoPhepTaoSoLuongLon()
    {
        var engine = new GuardEngine(new GuardOptions());
        var f = Run(engine, new[]
        {
            (Sample(0, 100), (WorldSample?)null),
            (Sample(Step, 100, items: Stack("(O)386", "Iridium Ore", 999, 100, -15)), null),
        });
        Assert.Single(f);
        Assert.True(f[0].Points > 15);
    }
}
