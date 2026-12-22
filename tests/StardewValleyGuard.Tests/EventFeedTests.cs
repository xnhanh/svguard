using System;
using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests;

/// <summary>Nhật ký sự kiện trong game: câu tiếng Việt dễ hiểu, gộp dòng lặp, lọc theo nhóm và người.</summary>
public class EventFeedTests
{
    private static DateTime _now = new(2026, 12, 21, 23, 0, 0);
    private static EventFeed Feed(int max = 500) => new(max, TimeSpan.FromSeconds(60), () => _now);

    private static Finding F(string rule, string summary, double pts, string name = "nhi") => new()
    {
        RuleId = rule, FarmerId = 3, FarmerName = name, Points = pts, Summary = $"{name}: {summary}", GameDay = 6, TimeOfDay = 1520,
    };

    [Fact]
    public void CheatTocDo_CauDeHieuCoTenVaDiem()
    {
        var (sev, text) = EventText.Describe(F("di-chuyen", "chạy nhanh 16 pixel mỗi tick", 4));
        Assert.Contains("Có vẻ nhi đang dùng cheat tốc độ", text);
        Assert.Contains("tốc độ di chuyển của nhi nhanh thất thường", text);
        Assert.Contains("+4 điểm", text);
        Assert.Equal(EventSeverity.Warning, sev);
    }

    [Fact]
    public void MoiLuat_CoCauRiengKhongLapTenNguoi()
    {
        foreach (var (rule, sum, expect) in new[]
        {
            ("nang-luong", "dùng công cụ mà năng lượng không giảm", "năng lượng vô hạn"),
            ("than-thiet", "thân thiết với Abigail tăng vọt 2000 điểm", "thân thiết"),
            ("cay-lon-nhanh", "cây lớn giữa ngày ở Farm: 16 cây", "cây lớn nhanh"),
            ("tuoi-nuoc", "60 ô đất được tưới cùng lúc ở Farm", "tự tưới nước"),
            ("nang-cap-cong-cu", "công cụ Axe lên cấp 4 không qua Clint", "Clint"),
            ("nghe-sai", "nghề không khớp kỹ năng", "nghề"),
            ("tao-tien", "tiền tăng 1.000.000g", "cheat tiền"),
        })
        {
            var (_, text) = EventText.Describe(F(rule, sum, 5));
            Assert.Contains(expect, text);
            Assert.DoesNotContain("nhi: nhi", text);
            Assert.StartsWith("Có vẻ nhi", text);
        }
    }

    [Fact]
    public void DiemLon_LaNguyHiem_DiemNho_LaLuuY()
    {
        Assert.Equal(EventSeverity.Danger, EventText.Describe(F("tao-tien", "tiền tăng", 2000)).severity);
        Assert.Equal(EventSeverity.Notice, EventText.Describe(F("tao-do", "đồ", 0.5)).severity);
    }

    [Fact]
    public void CauGhiDeSauPhat_DungYNguoiDung()
    {
        Assert.Contains("đã ghi đè farm sau khi đã áp dụng hình phạt", EventText.CropOverwrite("nhi", 2, false));
        Assert.Contains("chuyển sang làm héo", EventText.CropOverwrite("nhi", 3, true));
        Assert.Contains("làm héo", EventText.CropReverted("nhi", 9, 13, 4, kill: true, switchedToKill: true));
        Assert.Contains("4 cây không hủy được", EventText.CropReverted("nhi", 9, 13, 4, false, false));
    }

    [Fact]
    public void DongLienTiepCungKhoa_DuocGopTrongCuaSo()
    {
        var feed = Feed();
        var e1 = feed.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "A", 6, 1520, "k");
        _now = _now.AddSeconds(5);
        var e2 = feed.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "B", 6, 1530, "k");
        Assert.Same(e1, e2);
        Assert.Equal(2, e1.Count); Assert.Equal("B", e1.Text);
        Assert.Equal(1, feed.Count);
        _now = _now.AddMinutes(5);                                            // quá cửa sổ: dòng mới
        feed.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "C", 6, 1600, "k");
        Assert.Equal(2, feed.Count);
    }

    [Fact]
    public void KhongKhoa_KhongGop_VaGioiHanSoDong()
    {
        var feed = Feed(max: 10);
        for (int i = 0; i < 30; i++) feed.Add(EventSeverity.Info, EventCategory.System, 0, "", $"d{i}", 1, 600);
        Assert.Equal(10, feed.Count);
        Assert.Equal("d29", feed.Query().First().Text);                         // mới nhất trước
    }

    [Fact]
    public void LocTheoNhomNguoiVaMucDo()
    {
        var feed = Feed();
        feed.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "bat nhi", 1, 600);
        feed.Add(EventSeverity.Warning, EventCategory.Caught, 4, "sam", "bat sam", 1, 600);
        feed.Add(EventSeverity.Action, EventCategory.Action, 3, "nhi", "phat nhi", 1, 600);
        feed.Add(EventSeverity.Info, EventCategory.System, 0, "", "he thong", 1, 600);
        Assert.Equal(2, feed.Query(EventCategory.Caught).Count);
        Assert.Equal(3, feed.Query(farmerId: 3).Count);                          // nhi và dòng hệ thống chung
        Assert.Single(feed.Query(EventCategory.Action, 3));
        Assert.Equal(3, feed.Query(minSeverity: EventSeverity.Warning).Count);
        Assert.Equal(new[] { "nhi", "sam" }, feed.Players().Select(p => p.name).ToArray());
    }

    [Fact]
    public void GioTrongGame_DinhDang()
    {
        var feed = Feed();
        var e = feed.Add(EventSeverity.Info, EventCategory.System, 0, "", "x", 6, 905);
        Assert.Equal("Ngày 6, 09:05", e.GameTimeText);
        Assert.Equal("Ngày 6, 15:20", feed.Add(EventSeverity.Info, EventCategory.System, 0, "", "y", 6, 1520).GameTimeText);
    }

    [Fact]
    public void PhatVaTraNo_CauDayDu()
    {
        Assert.Contains("500", EventText.Fine("nhi", 500, 500, "buff tốc độ"));
        Assert.Contains("đã trả hết nợ", EventText.DebtPaid("nhi", 300, 0));
        Assert.Contains("còn nợ 100g", EventText.DebtPaid("nhi", 300, 100));
    }
}

/// <summary>Lưu nhật ký và hạn phạt qua lần mở game.</summary>
public class PersistenceTests
{
    private static DateTime _now = new(2026, 12, 21, 23, 0, 0);

    [Fact]
    public void NhatKy_GhiRoiNapLai_GiuNguyenThuTuNoiDungVaSoLanGop()
    {
        var a = new EventFeed(500, TimeSpan.FromSeconds(60), () => _now);
        a.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "A", 6, 1520, "k");
        _now = _now.AddSeconds(5);
        a.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "A2", 6, 1530, "k");        // gộp: Count 2
        a.Add(EventSeverity.Action, EventCategory.Action, 3, "nhi", "B", 6, 1540);
        var saved = a.Export();

        var b = new EventFeed(500, TimeSpan.FromSeconds(60), () => _now);
        b.Import(saved);
        var q = b.Query().Select(e => (e.Text, e.Count)).ToArray();
        Assert.Equal(new[] { ("B", 1), ("A2", 2) }, q);                                          // mới nhất trước
        Assert.Equal("Ngày 6, 15:30", b.Query()[1].GameTimeText);
        Assert.True(b.Version != 0);
    }

    [Fact]
    public void NhatKy_SauKhiNap_TiepTucGopVaSoThuTuKhongTrung()
    {
        var a = new EventFeed(500, TimeSpan.FromSeconds(60), () => _now);
        var e1 = a.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "A", 6, 1520, "k");
        var b = new EventFeed(500, TimeSpan.FromSeconds(60), () => _now);
        b.Import(a.Export());
        _now = _now.AddSeconds(10);
        var merged = b.Add(EventSeverity.Warning, EventCategory.Caught, 3, "nhi", "A+", 6, 1530, "k");
        Assert.Equal(2, merged.Count);                                                           // gộp vào dòng đã nạp
        var fresh = b.Add(EventSeverity.Info, EventCategory.System, 0, "", "mới", 6, 1600);
        Assert.True(fresh.Seq > e1.Seq);
    }

    [Fact]
    public void NhatKy_NapQuaNhieuDong_ChiGiuSoDongToiDa_VaBoQuaDuLieuHong()
    {
        var a = new EventFeed(1000, TimeSpan.FromSeconds(1), () => _now);
        for (int i = 0; i < 700; i++) { _now = _now.AddSeconds(2); a.Add(EventSeverity.Info, EventCategory.System, 0, "", $"d{i}", 1, 600); }
        var b = new EventFeed(500);
        b.Import(a.Export());
        Assert.Equal(500, b.Count);
        Assert.Equal("d699", b.Query().First().Text);
        var c = new EventFeed(500);
        c.Import(new[] { new EventDto(1, _now, 1, 600, EventSeverity.Info, null!, 0, null!, null!, 0, null!) });   // trường rỗng: không lỗi
        Assert.Equal(1, c.Count); Assert.Equal(1, c.Query()[0].Count);
    }

    private static (StardewValleyGuard.Tests.Simulation.Sim s, StardewValleyGuard.Tests.Simulation.SimFarmer f) Start(GuardOptions o)
    {
        var s = new StardewValleyGuard.Tests.Simulation.Sim(o);
        var f = s.Join(3, "nhi");
        s.Seconds(5);
        return (s, f);
    }

    [Fact]
    public void HanPhat_GhiRoiNapLai_VanConHieuLucDungSoNgay()
    {
        var o = new GuardOptions { PenaltySlowMachines = true, PenaltyMinLevel = ScoreLevel.Low, PenaltyDays = 3 };
        var (s, f) = Start(o);
        f.BuffSpeed = 10; s.Seconds(60); f.BuffSpeed = 0;
        int day = s.Day;
        Assert.True(s.Engine.IsPenalized(f.Id, day + 3));
        var saved = s.Engine.ExportPenalties(day);
        var version = s.Engine.RevertQueueVersion;
        Assert.True(version > 0);                                                                // đổi hạn phạt thì file được ghi lại

        var s2 = new StardewValleyGuard.Tests.Simulation.Sim(o);                                  // mở lại game: engine mới
        Assert.False(s2.Engine.IsPenalized(f.Id, day));
        s2.Engine.ImportPenalties(saved);
        Assert.True(s2.Engine.IsPenalized(f.Id, day + 3));                                        // còn hiệu lực tới ngày cũ
        Assert.False(s2.Engine.IsPenalized(f.Id, day + 4));
    }

    [Fact]
    public void HanPhat_NapKhongRutNganHanDangCo_VaXuatBoQuaHanDaQua()
    {
        var s = new StardewValleyGuard.Tests.Simulation.Sim(new GuardOptions());
        s.Engine.ImportPenalties(new[] { new PenaltyDto(3, 20) });
        s.Engine.ImportPenalties(new[] { new PenaltyDto(3, 10) });                                // hạn ngắn hơn không ghi đè
        Assert.True(s.Engine.IsPenalized(3, 20));
        Assert.Single(s.Engine.ExportPenalties(15));
        Assert.Empty(s.Engine.ExportPenalties(21));                                               // đã quá hạn: không ghi
    }
}
