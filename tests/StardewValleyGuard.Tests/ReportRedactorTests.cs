using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

public class ReportRedactorTests
{
    private static string R(string t, string? machine = "DESKTOP-ABC123") => ReportRedactor.Redact(t, new[]
    {
        (@"C:\Users\Jane Smith", "<home>"),
        (@"D:\Games\Steam\steamapps\common\Stardew Valley", "<game>"),
        (@"D:\Games\Steam\steamapps\common\Stardew Valley\Mods\StardewValleyGuard", "<mod>"),
    }, machine);

    [Fact]
    public void ThuMucCoKhoangTrang_BiCheTronVen_KhongConDuoiTen()
    {
        string o = R(@"mở C:\Users\Jane Smith\AppData\Roaming\x.log lỗi");
        Assert.DoesNotContain("Jane", o); Assert.DoesNotContain("Smith", o);
        Assert.Contains("<home>", o);
    }

    [Fact]
    public void DuongDanTrongJson_DauGachCheoKep_VanBiChe()
    {
        string o = R("{\"p\":\"D:\\\\Games\\\\Steam\\\\steamapps\\\\common\\\\Stardew Valley\\\\Mods\"}");
        Assert.DoesNotContain("Games", o); Assert.DoesNotContain("Steam", o);
        Assert.Contains("<game>", o);
    }

    [Fact]
    public void ThuMucModDaiHonThuMucGame_ThayTruoc()
    {
        string o = R(@"D:\Games\Steam\steamapps\common\Stardew Valley\Mods\StardewValleyGuard\logs\guard-20260101.log");
        Assert.StartsWith("<mod>", o);
    }

    [Fact]
    public void OdiaLa_BiCheBangQuyTacChung()
    {
        string o = R(@"E:\Backup\Save\farm.xml va /Users/bob/Library/x va /home/alice/.config");
        Assert.DoesNotContain("Backup", o); Assert.DoesNotContain("bob", o); Assert.DoesNotContain("alice", o);
    }

    [Fact]
    public void TenMayVaEmail_BiChe_KhongPhanBietHoaThuong()
    {
        string o = R("host desktop-abc123 gửi tới me@example.com");
        Assert.DoesNotContain("abc123", o, System.StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("example.com", o);
    }

    [Fact]
    public void TenNhanVatVaIdNguoiChoi_DuocGiu()
    {
        string o = R("REVERT farmer=76561198000000001 name=nhi money 5000→3000 rule=tao-tien");
        Assert.Equal("REVERT farmer=76561198000000001 name=nhi money 5000→3000 rule=tao-tien", o);
    }

    [Fact]
    public void KyTuDacBietTrongNhan_KhongPhaThayThe()
    {
        string o = ReportRedactor.Redact(@"C:\Users\a", new[] { (@"C:\Users\a", "$1<x>") });
        Assert.Equal("$1<x>", o);
    }

    [Fact]
    public void ChonLogGanNhat_ChiLayDungDinhDang_SapTheoNgayGiamDan()
    {
        var l = ReportRedactor.PickRecentLogs(new[] { "logs/guard-20260101.log", "logs/guard-20260103.log", "logs/other.log", "logs/guard-20260102.log", "logs/guard-2026.log" }, 2);
        Assert.Equal(new[] { "logs/guard-20260103.log", "logs/guard-20260102.log" }, l.ToArray());
    }
}
