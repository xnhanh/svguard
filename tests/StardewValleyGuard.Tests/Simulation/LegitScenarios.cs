using System.Linq;
using StardewValleyGuard.Core;
using Xunit;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Kịch bản chơi bình thường từ đầu tới cuối: không được bị cộng điểm (hoặc nằm dưới mức Thấp, nếu đã ghi rõ trong docs).</summary>
public class LegitScenarios
{
    private static (Sim sim, SimFarmer nhi) Start(GuardOptions? o = null)
    {
        var sim = new Sim(o);
        var nhi = sim.Join(3, "nhi");
        sim.Seconds(5);
        return (sim, nhi);
    }

    private static void AssertClean(Sim sim, SimFarmer f)
    {
        var bad = sim.For(f);
        Assert.True(bad.Count == 0, "Bị cộng điểm: " + string.Join(" | ", bad.Select(x => $"[{x.RuleId}] +{x.Points:0.0} {x.Summary}")));
        Assert.Equal(ScoreLevel.None, sim.Level(f));
        Assert.Empty(sim.WalnutAlerts);
    }

    // ---------- Tiền ----------

    [Fact]
    public void BanNongSanChoPierre_TienTangTheoGiaBan()
    {
        var (s, f) = Start();
        f.Place("SeedShop", LocationKind.Indoors); f.Set("(O)24", "Parsnip", 40, 35, -75); s.Rebase(f);
        f.Remove("(O)24", 40); f.Money += 1400; s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void BanDoCoNghePhuHoi_TienToiDa1Phay6LanGiaGoc()
    {
        var (s, f) = Start();
        f.Set("(O)348", "Wine", 5, 400, -26); s.Rebase(f);
        f.Remove("(O)348", 5); f.Money += (int)(5 * 400 * 1.5); s.Settle();    // nghề nghiệp cộng 50%
        AssertClean(s, f);
    }

    [Fact]
    public void GiaoHangCuoiNgay_TienVeSangNgayMoi()
    {
        var (s, f) = Start();
        f.Set("(O)24", "Parsnip", 100, 35, -75); s.Rebase(f);
        f.Remove("(O)24", 100); s.ShippingBin(f, 3500); s.Seconds(20);          // bỏ vào thùng, chờ tới tối
        s.NextDay(); f.Money += 3500; s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void TienThuongDonDacBietCuaThiTran()
    {
        var (s, f) = Start();
        s.OrderMoney(f, 5000); f.Money += 5000; s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void ViChung_LuatTienTatKhongBiBatNham()
    {
        var (s, f) = Start(); f.SeparateWallet = false; s.Frames(1);
        f.Money += 60_000; s.Settle();                                          // ví chung: không biết ai làm tiền tăng
        Assert.Empty(s.For(f, "tao-tien"));
    }

    // ---------- Đồ, rương, máy, công trình ----------

    [Fact]
    public void LayDoTuRuongTrongNha()
    {
        var (s, f) = Start(); f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Loc("FarmHouse").Containers["(O)334"] = 30; s.Frames(2);
        s.Loc("FarmHouse").Containers.Remove("(O)334"); f.Add("(O)334", "Copper Bar", 30, 60, -15); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void CrystalariumTrongShed_LayKimCuong()
    {
        var (s, f) = Start(); f.Place("Shed", LocationKind.Indoors); s.Frames(1);
        s.Loc("Shed").Machines["(O)72"] = 6; s.Seconds(30);                      // dãy 6 máy chạy xong
        s.Loc("Shed").Machines.Clear(); f.Add("(O)72", "Diamond", 6, 750, -2); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void ThungRuouKeg_LayRuou()
    {
        var (s, f) = Start(); f.Place("Shed", LocationKind.Indoors); s.Frames(1);
        s.Loc("Shed").Machines["(O)348"] = 12; s.Seconds(20);
        s.Loc("Shed").Machines.Clear(); f.Add("(O)348", "Wine", 12, 400, -26); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void LayBotTuMill_VaJunimoHut()
    {
        var (s, f) = Start();
        s.Loc("Farm").Containers["(O)246"] = 40; s.Loc("Farm").Containers["(O)262"] = 30; s.Seconds(10);
        s.Loc("Farm").Containers.Clear();
        f.Add("(O)246", "Wheat Flour", 40, 50, -26); f.Add("(O)262", "Wheat", 30, 25, -75); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void LayCaTuAoCa_Trung()
    {
        var (s, f) = Start();
        s.Loc("Farm").Machines["(O)812"] = 5; s.Seconds(10);
        s.Loc("Farm").Machines.Clear(); f.Add("(O)812", "Roe", 5, 30, -23); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void CheTao_NguyenLieuRaThanhPham()
    {
        var (s, f) = Start();
        f.Set("(O)334", "Copper Bar", 10, 60, -15); f.Set("(O)388", "Wood", 100, 2, -16); s.Rebase(f);
        f.Remove("(O)334", 10); f.Remove("(O)388", 100); f.Add("(O)94", "Spirit Torch", 3, 400, -9); s.Settle();   // chế tạo
        AssertClean(s, f);
    }

    [Fact]
    public void MuaDoOCuaHang_TienGiamDoTang()
    {
        var (s, f) = Start(); f.Money = 5000; s.Rebase(f);
        f.Place("SeedShop", LocationKind.Indoors); s.Frames(1);
        f.Money -= 1000; f.Add("(O)472", "Parsnip Seeds", 50, 20, -74); s.Settle();
        AssertClean(s, f);
    }

    // ---------- Thu thập ----------

    [Fact]
    public void ChatCay_NgoaiTroi_30Go()
    {
        var (s, f) = Start(); s.Frames(1);
        for (int i = 0; i < 3; i++) { f.Add("(O)388", "Wood", 10, 2, -16); s.Seconds(8); }
        AssertClean(s, f);
    }

    [Fact]
    public void KhaiThacTrongMo_QuangVaDaQuy()
    {
        var (s, f) = Start(); f.Place("UndergroundMine40", LocationKind.Mine); s.Frames(1);
        f.Add("(O)378", "Copper Ore", 6, 5, -15); s.Seconds(6);
        f.Add("(O)380", "Iron Ore", 4, 10, -15); s.Seconds(6);
        f.Add("(O)72", "Diamond", 1, 750, -2); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void ThuHoachTrongNhaKinh_VaChauCayTrongNha()
    {
        var (s, f) = Start(); f.Place("Greenhouse", LocationKind.Greenhouse); s.Frames(1);
        s.Loc("Greenhouse").Machines["(O)454"] = 24;                   // 12 cây Ancient Fruit chín (mỗi cây tính 2 quả)
        s.Seconds(3);
        s.Loc("Greenhouse").Machines.Clear(); f.Add("(O)454", "Ancient Fruit", 12, 550, -79); s.Seconds(5);
        f.Place("FarmHouse", LocationKind.Indoors); s.Frames(1);
        s.Loc("FarmHouse").Machines["(O)24"] = 6;                      // chậu cây trong nhà
        s.Seconds(2); s.Loc("FarmHouse").Machines.Clear(); f.Add("(O)24", "Parsnip", 3, 35, -75); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void ThuHoachCa100CayAncientFruit_TrongMotPhut_KhongBiBatNham()
    {
        var (s, f) = Start(); f.Place("Greenhouse", LocationKind.Greenhouse); s.Frames(1);
        s.Loc("Greenhouse").Machines["(O)454"] = 200;
        s.Seconds(2);
        for (int i = 0; i < 100; i++)                                        // mỗi nửa giây hái một cây
        {
            s.Loc("Greenhouse").Machines["(O)454"] -= 2; f.Add("(O)454", "Ancient Fruit", 1, 550, -79); s.Frames(1);
        }
        s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void HaiQuaTrenCayAnQua_TaoVaCam()
    {
        var (s, f) = Start(); f.Place("Farm", LocationKind.Outdoors); s.Frames(1);
        s.Loc("Farm").Machines["(O)613"] = 9; s.Seconds(2);
        s.Loc("Farm").Machines.Clear(); f.Add("(O)613", "Apple", 9, 100, -79); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void CauCa_NgoaiTroi()
    {
        var (s, f) = Start(); f.Place("Beach", LocationKind.Outdoors); s.Frames(1);
        for (int i = 0; i < 4; i++) { f.Add("(O)130", "Tuna", 1, 100, -4); s.Seconds(12); }
        AssertClean(s, f);
    }

    // ---------- Geode ----------

    [Fact]
    public void DapGeodeODeClint_NhieuLoaiKhoangSan()
    {
        var (s, f) = Start(); f.Place("Blacksmith", LocationKind.Indoors); s.Frames(1);
        f.Set("(O)535", "Geode", 10, 50, 0, geode: true); f.Set("(O)749", "Omni Geode", 3, 0, 0, geode: true); s.Rebase(f);
        for (int i = 0; i < 10; i++) { f.Remove("(O)535", 1); s.Seconds(1); f.Add("(O)538", "Alamite", 1, 150, -12); s.Seconds(2); }
        for (int i = 0; i < 3; i++) { f.Remove("(O)749", 1); s.Seconds(1); f.Add("(O)390", "Stone", 15, 2, -16); s.Seconds(2); }
        f.Add("(O)74", "Prismatic Shard", 1, 2000, -2); s.Settle();
        AssertClean(s, f);
    }

    // ---------- Đá quý Qi, Óc chó vàng ----------

    [Fact]
    public void XongDonQi_NhanDaQuy_VaTienThuong()
    {
        var (s, f) = Start();
        s.QiClaim(f, 25); f.QiGems += 25; s.Seconds(5);
        s.OrderMoney(f, 3000); f.Money += 3000; s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void DonQi_DaQuyDenTruocNguonMotChut_TrongHanChoMang()
    {
        var (s, f) = Start();
        f.QiGems += 25; s.Seconds(2);                                            // Đá quý tới trước nguồn 2 giây
        s.QiClaim(f, 25); s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void TieuDaQuyODuaCuaHangQi_VaDoiOcChoLayDaQuy()
    {
        var (s, f) = Start();
        f.QiGems = 100; s.Rebase(f); s.WalnutFound = 60; s.WalnutBalance = 60; s.WalnutKeys.AddRange(Enumerable.Range(0, 60).Select(i => "Bush_X_" + i)); s.Seconds(5);
        f.QiGems -= 60; s.Seconds(3);                                            // mua đồ bằng Đá quý
        s.WalnutBalance -= 5; s.TeamGems(10); f.QiGems += 10; s.Settle();       // đổi 5 Óc chó lấy 10 Đá quý (số đang có giảm, số tìm thấy giữ nguyên)
        AssertClean(s, f);
    }

    [Fact]
    public void NhatDaQuyRoiTrongMo_QuaiVaThung()
    {
        var (s, f) = Start(); f.Place("UndergroundMine45", LocationKind.Mine); s.Frames(1);
        s.Loc("UndergroundMine45").Ground["(O)858"] = 3; s.Seconds(2);
        s.Loc("UndergroundMine45").Ground.Clear(); f.QiGems += 3; s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void OcChoVang_NhatTungQua_ThuongPhatTuDaoVaDoiLayDaQuy()
    {
        var (s, f) = Start();
        s.WalnutKeys.Add("Bush_IslandNorth_13_33"); s.Seconds(2); s.WalnutFound += 1; s.WalnutBalance += 1;
        s.WalnutKeys.Add("IslandGourmand1"); s.Seconds(3); s.WalnutFound += 5; s.WalnutBalance += 5;
        s.WalnutLimited["MusselStone"] = 5; s.Seconds(2); s.WalnutFound += 5; s.WalnutBalance += 5;
        s.CoconutCracked = true; s.Seconds(2); s.WalnutFound += 1; s.WalnutBalance += 1;
        s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void MuaGoldenParrot_BangVang()
    {
        var (s, f) = Start();
        s.WalnutFound = 20; s.WalnutBalance = 5; s.WalnutKeys.AddRange(Enumerable.Range(0, 15).Select(i => "Bush_X_" + i)); s.Seconds(5);
        s.ParrotActivated = true; s.WalnutFound = 130; s.WalnutBalance = 115; s.Settle();
        AssertClean(s, f);
    }

    // ---------- Kỹ năng ----------

    [Fact]
    public void LenCapKyNangBinhThuong_QuaNhieuKyNang()
    {
        var (s, f) = Start();
        // 90 giây chơi: mỗi lần chụp (0,5 giây) kỹ năng nhận vài chục kinh nghiệm, lên cấp khi vượt mốc của game.
        for (int i = 0; i < 400; i++)
        {
            for (int skill = 0; skill < 5; skill++) { f.Xp[skill] += 8 + 12 * (4 - skill); f.Levels[skill] = SkillMath.LevelFromXp(f.Xp[skill]); }
            s.Frames(1);
        }
        s.Settle();
        AssertClean(s, f);
        Assert.True(f.Levels[0] >= 8);
    }

    // ---------- Di chuyển ----------

    [Fact]
    public void DiBoChayBinhThuong_QuanhTrangTrai() { var (s, f) = Start(); s.Walk(f, 5.5, 60); s.Settle(); AssertClean(s, f); }

    [Fact]
    public void UongCaPheVaThuocTangToc() { var (s, f) = Start(); s.Walk(f, 9, 60); s.Settle(); AssertClean(s, f); }

    [Fact]
    public void CuoiNgua_NhanhHonDiBo() { var (s, f) = Start(); f.Mounted = true; s.Walk(f, 15, 60); s.Settle(); AssertClean(s, f); }

    [Fact]
    public void DoiDiaDiemNhieuLan_CuaCauThangMoXuongTang()
    {
        var (s, f) = Start();
        string[] route = { "FarmHouse", "Farm", "BusStop", "Town", "SeedShop", "Town", "Mountain", "Mine", "UndergroundMine1", "UndergroundMine2", "UndergroundMine3" };
        foreach (var name in route)
        {
            var kind = name.StartsWith("Underground") ? LocationKind.Mine : name is "FarmHouse" or "SeedShop" or "Mine" ? LocationKind.Indoors : LocationKind.Outdoors;
            f.Place(name, kind, x: 3000 + name.Length * 700, y: 200 + name.Length * 150);   // vị trí nhảy xa vì sang bản đồ khác
            s.Seconds(4);
        }
        AssertClean(s, f);
    }

    [Fact]
    public void ChamTuongRoiXoayNguoi_KhongBiTinhXuyenTuong()
    {
        var (s, f) = Start(); f.Place("Town", LocationKind.Outdoors); s.Frames(1);
        for (int i = 0; i < 20; i++)
        {
            f.InsideWall = i % 4 == 0; s.Walk(f, 5.5, 1); // lúc chạm tường lúc không, không đủ 4 lần liên tiếp
        }
        s.Settle(); AssertClean(s, f);
    }

    [Fact]
    public void KetTrongTuongKhongDiChuyen_KhongBiTinh()
    {
        var (s, f) = Start(); f.InsideWall = true; s.Seconds(30); s.Settle(); AssertClean(s, f);
    }

    [Fact]
    public void Totem_DichChuyenVeTrangTraiTuChinhTrangTrai_MotLan_DuoiMucThap()
    {
        var (s, f) = Start();
        f.X += 3200; f.Y -= 1500; s.Settle();                                    // Warp Totem, Return Scepter hoặc cảnh phim: cùng tên địa điểm
        Assert.Equal(ScoreLevel.None, s.Level(f));
        Assert.True(s.For(f).Sum(x => x.Points) <= 3.0 + 1e-9);                  // đúng mức 3 điểm đã ghi trong docs, một lần không báo
    }

    [Fact]
    public void CanhPhimTinhCam_DatNhanVatRoiChayBinhThuong()
    {
        var (s, f) = Start(); f.Place("Saloon", LocationKind.Indoors, x: 400, y: 400); s.Seconds(3);
        f.X = 2600; f.Y = 900; s.Seconds(2);                                     // cảnh phim đặt vị trí
        s.Walk(f, 3, 20); s.Settle();
        Assert.Equal(ScoreLevel.None, s.Level(f));
        Assert.True(s.For(f).Sum(x => x.Points) <= 3.0 + 1e-9);
    }

    // ---------- Tổng hợp ----------

    [Fact]
    public void MotNgayChoiDayDu_NhieuHoatDongHopLeXenKe_KhongBiTinhGi()
    {
        var (s, f) = Start();
        f.Place("Farm", LocationKind.Outdoors); s.Walk(f, 5.5, 20);
        f.Add("(O)388", "Wood", 15, 2, -16); s.Seconds(5);
        f.Set("(O)24", "Parsnip", 30, 35, -75); s.Rebase(f); s.Seconds(3);
        f.Place("SeedShop", LocationKind.Indoors); s.Seconds(3);
        f.Remove("(O)24", 30); f.Money += 1050; s.Seconds(3);
        f.Money -= 500; f.Add("(O)472", "Parsnip Seeds", 25, 20, -74); s.Seconds(3);
        f.Place("Blacksmith", LocationKind.Indoors);
        f.Set("(O)535", "Geode", 4, 50, 0, geode: true); s.Rebase(f); s.Seconds(2);
        for (int i = 0; i < 4; i++) { f.Remove("(O)535", 1); s.Seconds(1); f.Add("(O)539", "Calcite", 1, 75, -12); s.Seconds(2); }
        f.Place("UndergroundMine20", LocationKind.Mine); s.Walk(f, 5.5, 15);
        f.Add("(O)378", "Copper Ore", 8, 5, -15); s.Seconds(5);
        s.Loc("UndergroundMine20").Ground["(O)858"] = 1; s.Seconds(1); s.Loc("UndergroundMine20").Ground.Clear(); f.QiGems += 1; s.Seconds(3);
        f.Place("Farm", LocationKind.Outdoors); s.Walk(f, 5.5, 10);
        s.ShippingBin(f, 800); f.Remove("(O)378", 8); s.Seconds(20); s.NextDay(); f.Money += 800; s.Settle();
        AssertClean(s, f);
    }

    [Fact]
    public void HaiNguoiChoiBinhThuongCungLuc_KhongAiBiTinh()
    {
        var s = new Sim();
        var a = s.Join(3, "nhi"); var b = s.Join(4, "huy");
        s.Seconds(5);
        a.Set("(O)24", "Parsnip", 20, 35, -75); b.Set("(O)388", "Wood", 50, 2, -16); s.Rebase(a); s.Rebase(b);
        a.Remove("(O)24", 20); a.Money += 700; b.Place("Forest", LocationKind.Outdoors); s.Walk(b, 5.5, 30);
        s.QiClaim(a, 10); a.QiGems += 10; s.Settle();
        AssertClean(s, a); AssertClean(s, b);
    }

    [Fact]
    public void ChoiBinhThuongSuot10Phut_ThoiGianDaiKhongTichLuyDiemSai()
    {
        var (s, f) = Start();
        for (int minute = 0; minute < 10; minute++)
        {
            f.Set("(O)24", "Parsnip", 10, 35, -75); s.Rebase(f); s.Seconds(5);
            f.Remove("(O)24", 10); f.Money += 350; s.Seconds(5);
            s.Walk(f, 5.5, 20);
            f.Add("(O)388", "Wood", 5, 2, -16); s.Seconds(20);
        }
        s.Settle();
        AssertClean(s, f);
    }
}
