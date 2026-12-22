using System;
using System.Linq;
using StardewValleyGuard.Core;
using StardewValleyGuard.Tests.Simulation;
using Xunit;

namespace StardewValleyGuard.Tests;

public class LocalizationTests
{
    private static void InEnglish(Action a)
    {
        Loc.English = true;
        try { a(); } finally { Loc.English = false; }
    }

    [Fact]
    public void MacDinhLaTiengViet()
    {
        Assert.False(Loc.English);
        Assert.Equal("thấp", Messages.LevelName(ScoreLevel.Low));
    }

    [Fact]
    public void TiengAnh_TenMucDiem()
    {
        InEnglish(() =>
        {
            Assert.Equal("low", Messages.LevelName(ScoreLevel.Low));
            Assert.Equal("very high", Messages.LevelName(ScoreLevel.VeryHigh));
        });
    }

    [Fact]
    public void TiengAnh_TaoTienVaDichChuyen_CauNhatKyLaTiengAnh_VaVanNhanDuocLoai()
    {
        InEnglish(() =>
        {
            var s = new Sim();
            var f = s.Join(3, "nhi");
            s.Seconds(5);
            f.Money += 100_000; s.Settle();
            f.X += 3000; f.Y += 800; s.Seconds(3);

            var money = s.For(f, "tao-tien").First();
            var move = s.For(f, "di-chuyen").First();
            string moneyText = EventText.Describe(money).text;
            string moveText = EventText.Describe(move).text;
            Assert.Contains("money cheat", moneyText);
            Assert.Contains("teleported", moveText);          // nhận ra loại dịch chuyển qua câu tiếng Anh
            Assert.DoesNotContain("dịch chuyển", moveText);
            Assert.DoesNotContain("không rõ nguồn", money.Explanation);
        });
    }

    [Fact]
    public void TiengAnh_MoiMucCaiDatCoBanTiengAnhHoacGiuNguyen()
    {
        // Loc.Tr không có bản dịch thì trả lại chữ gốc, không bao giờ ném lỗi hay trả rỗng
        InEnglish(() =>
        {
            Assert.Equal("chữ chưa dịch", Loc.Tr("chữ chưa dịch"));
            Loc.Add("thử", "test");
            Assert.Equal("test", Loc.Tr("thử"));
        });
        Assert.Equal("thử", Loc.Tr("thử"));
    }
}
