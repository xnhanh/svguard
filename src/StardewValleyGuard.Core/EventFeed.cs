using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Mức quan trọng của một dòng nhật ký (quyết định màu hiển thị).</summary>
public enum EventSeverity
{
    /// <summary>Thông tin: nguồn hợp lệ, mod được phép, người vào ván.</summary>
    Info = 0,
    /// <summary>Đáng chú ý nhưng nhẹ.</summary>
    Notice = 1,
    /// <summary>Có vẻ cheat.</summary>
    Warning = 2,
    /// <summary>Cheat rõ ràng hoặc điểm lớn.</summary>
    Danger = 3,
    /// <summary>Mod đã phản ứng: hủy, phạt, làm héo.</summary>
    Action = 4,
}

/// <summary>Nhóm dùng để lọc nhật ký trong game.</summary>
public static class EventCategory
{
    public const string Caught = "Bị bắt";
    public const string Action = "Phản ứng";
    public const string System = "Hệ thống";
    public static readonly string[] All = { Caught, Action, System };
}

/// <summary>Một dòng nhật ký sự kiện, viết bằng câu tiếng Việt dễ hiểu.</summary>
public sealed class GuardEvent
{
    public long Seq { get; init; }
    public DateTime RealTime { get; set; }
    public int Day { get; set; }
    public int TimeOfDay { get; set; }
    public EventSeverity Severity { get; init; }
    public string Category { get; init; } = "";
    public long FarmerId { get; init; }
    public string FarmerName { get; init; } = "";
    public string Text { get; set; } = "";
    /// <summary>Số lần liên tiếp cùng một việc (gộp để nhật ký không bị tràn bởi cùng một cheat chạy liên tục).</summary>
    public int Count { get; set; } = 1;
    /// <summary>Khóa gộp: các dòng liên tiếp cùng khóa trong cửa sổ thời gian được gộp thành một.</summary>
    public string MergeKey { get; init; } = "";
    /// <summary>Loại hoàn tác (xem <see cref="UndoKinds"/>), rỗng nếu dòng này không hoàn tác được.</summary>
    public string UndoKind { get; set; } = "";
    /// <summary>Dữ liệu để hoàn tác (xem <see cref="UndoPayload"/>).</summary>
    public string UndoData { get; set; } = "";
    /// <summary>Đã hoàn tác rồi: không hoàn tác hai lần.</summary>
    public bool Undone { get; set; }
    public bool CanUndo => UndoKind.Length > 0 && !Undone;

    /// <summary>Giờ trong game dạng "Ngày 6, 15:20".</summary>
    public string GameTimeText => Loc.English ? $"Day {Day}, {TimeOfDay / 100 % 24:00}:{TimeOfDay % 100:00}" : $"Ngày {Day}, {TimeOfDay / 100 % 24:00}:{TimeOfDay % 100:00}";
}

/// <summary>Bộ đệm nhật ký sự kiện trong bộ nhớ (hiện trong menu của game). Log đầy đủ vẫn nằm trong file log của mod.</summary>
public sealed class EventFeed
{
    private readonly List<GuardEvent> _events = new();
    private long _seq;
    private readonly int _max;
    private readonly TimeSpan _mergeWindow;
    private readonly Func<DateTime> _clock;

    public EventFeed(int max = 500, TimeSpan? mergeWindow = null, Func<DateTime>? clock = null)
    {
        _max = Math.Max(10, max);
        _mergeWindow = mergeWindow ?? TimeSpan.FromSeconds(90);
        _clock = clock ?? (() => DateTime.Now);
    }

    /// <summary>Tăng mỗi khi có dòng mới hay dòng được gộp: menu dùng để biết cần vẽ lại.</summary>
    public long Version => _seq;

    public int Count => _events.Count;

    public GuardEvent Add(EventSeverity sev, string category, long farmerId, string farmerName, string text, int day, int timeOfDay, string? mergeKey = null, string? undoKind = null, string? undoData = null)
    {
        var now = _clock();
        if (!string.IsNullOrEmpty(mergeKey))
        {
            var last = _events.LastOrDefault(e => e.MergeKey == mergeKey);
            if (last != null && now - last.RealTime <= _mergeWindow)
            {
                last.Count++;
                last.RealTime = now; last.Day = day; last.TimeOfDay = timeOfDay;
                if (!string.IsNullOrEmpty(undoKind) && last.UndoKind == undoKind && !last.Undone) last.UndoData = UndoPayload.Merge(undoKind, last.UndoData, undoData ?? "");
                last.Text = text;
                _seq++;
                return last;
            }
        }
        var ev = new GuardEvent
        {
            Seq = ++_seq, RealTime = now, Day = day, TimeOfDay = timeOfDay, Severity = sev, Category = category,
            FarmerId = farmerId, FarmerName = farmerName, Text = text, MergeKey = mergeKey ?? "", UndoKind = undoKind ?? "", UndoData = undoData ?? "",
        };
        _events.Add(ev);
        if (_events.Count > _max) _events.RemoveRange(0, _events.Count - _max);
        return ev;
    }

    public void Clear() { _events.Clear(); _seq++; }

    public GuardEvent? FindBySeq(long seq) => _events.FirstOrDefault(e => e.Seq == seq);

    /// <summary>Đánh dấu một dòng đã hoàn tác. Trả về false nếu không có dòng đó hoặc đã hoàn tác rồi (không hoàn tác hai lần).</summary>
    public bool MarkUndone(long seq)
    {
        var e = FindBySeq(seq);
        if (e == null || e.Undone || e.UndoKind.Length == 0) return false;
        e.Undone = true;
        _seq++;
        return true;
    }

    /// <summary>Các dòng còn hoàn tác được, mới nhất trước.</summary>
    public List<GuardEvent> Undoable(long farmerId = 0) =>
        _events.Where(e => e.CanUndo && (farmerId == 0 || e.FarmerId == farmerId)).Reverse().ToList();

    /// <summary>Các dòng theo thứ tự cũ tới mới, để ghi ra file.</summary>
    public List<EventDto> Export() => _events.Select(e => new EventDto(e.Seq, e.RealTime, e.Day, e.TimeOfDay, e.Severity, e.Category, e.FarmerId, e.FarmerName, e.Text, e.Count, e.MergeKey, e.UndoKind, e.UndoData, e.Undone)).ToList();

    /// <summary>Nạp các dòng đã ghi (cũ tới mới) vào bộ đệm đang rỗng. Giữ tối đa số dòng cho phép; số thứ tự tiếp tục từ dòng lớn nhất.</summary>
    public void Import(IEnumerable<EventDto> events)
    {
        foreach (var d in events.OrderBy(d => d.Seq))
        {
            _events.Add(new GuardEvent
            {
                Seq = d.Seq, RealTime = d.RealTime, Day = d.Day, TimeOfDay = d.TimeOfDay, Severity = d.Severity, Category = d.Category ?? "",
                FarmerId = d.FarmerId, FarmerName = d.FarmerName ?? "", Text = d.Text ?? "", Count = Math.Max(1, d.Count), MergeKey = d.MergeKey ?? "", UndoKind = d.UndoKind ?? "", UndoData = d.UndoData ?? "", Undone = d.Undone,
            });
            _seq = Math.Max(_seq, d.Seq);
        }
        if (_events.Count > _max) _events.RemoveRange(0, _events.Count - _max);
        _seq++;
    }

    /// <summary>Các dòng mới nhất trước, đã lọc theo nhóm (null là tất cả), người chơi (0 là tất cả) và mức tối thiểu.</summary>
    public List<GuardEvent> Query(string? category = null, long farmerId = 0, EventSeverity minSeverity = EventSeverity.Info)
    {
        IEnumerable<GuardEvent> q = _events;
        if (!string.IsNullOrEmpty(category)) q = q.Where(e => e.Category == category);
        if (farmerId != 0) q = q.Where(e => e.FarmerId == farmerId || e.FarmerId == 0);
        if (minSeverity > EventSeverity.Info) q = q.Where(e => e.Severity >= minSeverity);
        return q.Reverse().ToList();
    }

    /// <summary>Tên người chơi đã xuất hiện trong nhật ký (để lọc).</summary>
    public List<(long id, string name)> Players() =>
        _events.Where(e => e.FarmerId != 0).GroupBy(e => e.FarmerId).Select(g => (g.Key, g.Last().FarmerName)).OrderBy(p => p.Item2).ToList();
}

/// <summary>Viết các sự kiện của mod thành câu tiếng Việt dễ hiểu cho nhật ký trong game.</summary>
public static class EventText
{
    private static string StripName(string summary, string name) =>
        summary.StartsWith(name + ": ", StringComparison.Ordinal) ? summary.Substring(name.Length + 2) : summary;

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    private static string Points(double p) => Loc.T($"+{p:0.#} điểm", $"+{p:0.#} points");

    private static bool Has(Finding f, string vi, string en) => f.Summary.Contains(vi) || f.Summary.Contains(en);

    /// <summary>Câu mô tả một phát hiện, kèm điểm.</summary>
    public static (EventSeverity severity, string text) Describe(Finding f)
    {
        string n = f.FarmerName.Length > 0 ? f.FarmerName : Loc.T("Người chơi", "A player");
        string body = StripName(f.Summary, f.FarmerName);
        string lead = f.RuleId switch
        {
            "di-chuyen" when Has(f, "buff tốc độ", "speed buff") => Loc.T($"Có vẻ {n} đang dùng cheat tốc độ: {body}", $"{n} seems to be using a speed cheat: {body}"),
            "di-chuyen" when Has(f, "chạy nhanh", "running") => Loc.T($"Có vẻ {n} đang dùng cheat tốc độ, tốc độ di chuyển của {n} nhanh thất thường: {body}", $"{n} seems to be using a speed cheat, moving abnormally fast: {body}"),
            "di-chuyen" when Has(f, "dịch chuyển", "teleport") => Loc.T($"{n} dịch chuyển bất thường: {body}", $"{n} teleported abnormally: {body}"),
            "di-chuyen" when Has(f, "xuyên", "through") => Loc.T($"Có vẻ {n} đi xuyên tường: {body}", $"{n} seems to be walking through walls: {body}"),
            "di-chuyen" when Has(f, "buff lạ", "unknown buff") => Loc.T($"{n} có buff lạ không thuộc game: {body}", $"{n} has an unknown buff that is not from the game: {body}"),
            "nang-luong" => Loc.T($"Có vẻ {n} dùng cheat năng lượng vô hạn: dùng công cụ nhiều lần mà năng lượng không giảm", $"{n} seems to be using an infinite energy cheat: used tools many times without losing energy"),
            "than-thiet" => Loc.T($"Có vẻ {n} dùng cheat thân thiết NPC: {body}", $"{n} seems to be using a friendship cheat: {body}"),
            "cay-lon-nhanh" => Loc.T($"Có vẻ {n} dùng cheat cây lớn nhanh: {body}", $"{n} seems to be using a fast crop growth cheat: {body}"),
            "tuoi-nuoc" => Loc.T($"Có vẻ {n} dùng cheat tự tưới nước: {body}", $"{n} seems to be using an auto-watering cheat: {body}"),
            "nang-cap-cong-cu" => Loc.T($"Có vẻ {n} nâng cấp công cụ không qua Clint: {body}", $"{n} seems to have upgraded a tool without Clint: {body}"),
            "nghe-sai" => Loc.T($"Có vẻ {n} dùng cheat đổi nghề hay đặt cấp: {body}", $"{n} seems to be using a profession or level cheat: {body}"),
            "iridium" => Loc.T($"Có vẻ {n} dùng cheat thêm đồ chất lượng Iridium: {body}", $"{n} seems to be using a cheat that adds Iridium-quality items: {body}"),
            "may-nhanh" => Loc.T($"Có vẻ {n} dùng cheat chạy nhanh máy chế biến: {body}", $"{n} seems to be using a cheat that speeds up machines: {body}"),
            "tui-do" => Loc.T($"Có vẻ {n} dùng cheat mở rộng túi đồ: {body}", $"{n} seems to be using a backpack size cheat: {body}"),
            "vat-nuoi" => Loc.T($"Có vẻ {n} dùng cheat tình cảm vật nuôi: {body}", $"{n} seems to be using an animal friendship cheat: {body}"),
            "xay-nhanh" => Loc.T($"Có vẻ {n} dùng cheat xây nhanh công trình: {body}", $"{n} seems to be using a fast construction cheat: {body}"),
            "nang-nha" => Loc.T($"Có vẻ {n} dùng cheat nâng cấp nhà: {body}", $"{n} seems to be using a house upgrade cheat: {body}"),
            "ky-nang" => Loc.T($"Có vẻ {n} dùng cheat kỹ năng: {body}", $"{n} seems to be using a skill cheat: {body}"),
            "tao-tien" => Loc.T($"Có vẻ {n} dùng cheat tiền: {body}", $"{n} seems to be using a money cheat: {body}"),
            "tao-do" => Loc.T($"Có vẻ {n} dùng cheat tạo đồ: {body}", $"{n} seems to be using an item cheat: {body}"),
            "tao-da-quy-qi" => Loc.T($"Có vẻ {n} dùng cheat Đá quý Qi: {body}", $"{n} seems to be using a Qi Gem cheat: {body}"),
            _ => Loc.T($"Nghi {n}: {body}", $"Suspicious: {n}: {body}"),
        };
        var sev = f.Points >= 20 ? EventSeverity.Danger : f.Points >= 3 ? EventSeverity.Warning : EventSeverity.Notice;
        if (f.Experimental) return (EventSeverity.Notice, Loc.T($"[Thử nghiệm, có thể bắt nhầm] {Cap(lead)} (chỉ ghi nhật ký, không tính điểm)", $"[Experimental, may be a false alarm] {Cap(lead)} (log only, no points)"));
        return (sev, $"{Cap(lead)} ({Points(f.Points)})");
    }

    public static string LevelReached(string name, ScoreLevel level, double score) =>
        Loc.T($"{name} lên mức đáng ngờ \"{Messages.LevelName(level)}\" ({score:0} điểm)", $"{name} reached suspicion level \"{Messages.LevelName(level)}\" ({score:0} points)");

    public static string MoneyReverted(string name, string what) => Loc.T($"Đã lấy lại {what} gian lận của {name}", $"Took back {name}'s cheated {what}");
    public static string RevertPlanned(string name, string what, double seconds) => Loc.T($"Sẽ lấy lại {what} của {name} sau khoảng {seconds:0} giây", $"Will take back {name}'s {what} in about {seconds:0} seconds");
    public static string RevertIneffective(string name) => Loc.T($"{name} đã ghi đè lại phần vừa bị hủy (máy họ giữ lại tiền): mod ngừng hủy ngầm với họ tới hết ngày game, vẫn ghi nhật ký và phạt theo cấu hình", $"{name} overwrote what was just reverted (their machine keeps the money): the mod stops silent revert for them until the end of the game day, and still logs and fines as configured");

    public static string CropRevertPlanned(string name, int crops, double seconds) => Loc.T($"Sẽ xử lý {crops} cây bị cheat của {name} sau khoảng {seconds:0} giây", $"Will handle {crops} cheated crops of {name} in about {seconds:0} seconds");

    public static string CropReverted(string name, int applied, int total, int lost, bool kill, bool switchedToKill)
    {
        string how = kill ? (switchedToKill ? Loc.T("làm héo (vì {0} đã ghi đè lại)", "withered (because {0} overwrote it)") : Loc.T("làm héo", "withered")) : Loc.T("đặt lại giai đoạn lớn", "reset the growth stage of");
        string head = Loc.T($"Đã {string.Format(how, name)} {applied}/{total} cây bị cheat của {name}", $"{Cap(string.Format(how, name))} {applied}/{total} cheated crops of {name}");
        return lost > 0 ? Loc.T($"{head}; {lost} cây không hủy được vì đã bị thu hoạch hay đổi", $"{head}; {lost} could not be reverted because they were harvested or changed") : head;
    }

    public static string CropOverwrite(string name, int consecutive, bool switchedToKill) =>
        switchedToKill
            ? Loc.T($"{name} đã ghi đè lại cây ngay sau khi bị hủy ({consecutive} lần liên tiếp): mod chuyển sang làm héo cây bị cheat", $"{name} overwrote the crops right after they were reverted ({consecutive} times in a row): the mod switches to withering the cheated crops")
            : Loc.T($"{name} đã ghi đè farm sau khi đã áp dụng hình phạt (lần {consecutive}/3)", $"{name} overwrote the farm after the penalty was applied (time {consecutive}/3)");

    public static string Fine(string name, int amount, int debt, string reason) =>
        Loc.T($"Phạt {name} {amount:N0}g ({reason}); nợ còn {debt:N0}g", $"Fined {name} {amount:N0}g ({reason}); debt left {debt:N0}g");

    public static string DebtPaid(string name, int paid, int left) =>
        left == 0 ? Loc.T($"{name} đã trả hết nợ (trừ {paid:N0}g)", $"{name} paid off the debt ({paid:N0}g taken)") : Loc.T($"Trừ {paid:N0}g nợ của {name}; còn nợ {left:N0}g", $"Took {paid:N0}g of {name}'s debt; {left:N0}g left");
}

/// <summary>Các loại hoàn tác. Dữ liệu từng loại: xem <see cref="UndoPayload"/>.</summary>
public static class UndoKinds
{
    /// <summary>Trả lại tiền đã hủy (amount).</summary>
    public const string Money = "money";
    /// <summary>Trả lại tiền đã trừ vào nợ (amount).</summary>
    public const string Refund = "refund";
    /// <summary>Xóa phần nợ vừa phạt hay vừa tạo (amount); phần đã bị trừ rồi thì trả lại bằng tiền.</summary>
    public const string Debt = "debt";
    /// <summary>Trừ lại điểm nghi ngờ (points).</summary>
    public const string Score = "score";
    /// <summary>Hủy cây (kiểu reset hoặc kill): khôi phục cây (items).</summary>
    public const string Crop = "crop";
    /// <summary>Máy bị chậm: bớt số phút đã cộng (loc, x, y, extra).</summary>
    public const string PenaltyMachine = "penalty-machine";
    /// <summary>Vật nuôi bị trừ tâm trạng và tình cảm: cộng lại (points).</summary>
    public const string PenaltyAnimal = "penalty-animal";
    /// <summary>Cây bị bỏ lớn một đêm: cho lớn lại (items).</summary>
    public const string PenaltyCrop = "penalty-crop";
    /// <summary>Đồ dính cheat đã lấy lại khỏi rương: trả lại vào rương (loc, x, y, item, count).</summary>
    public const string ChestItem = "chest-item";
    /// <summary>Máy đã đặt lại thời gian chờ: đặt về số phút cheat (items).</summary>
    public const string FixMachine = "fix-machine";
    /// <summary>Vật nuôi đã đưa tình cảm về mức cũ: đặt lại số cheat (items).</summary>
    public const string FixAnimal = "fix-animal";
}

/// <summary>Dữ liệu hoàn tác dạng chuỗi "khóa=giá trị|khóa=giá trị" (không dùng ký tự | và = trong giá trị).</summary>
public static class UndoPayload
{
    public static string Encode(params (string key, object value)[] pairs) =>
        string.Join("|", pairs.Select(p => p.key + "=" + Clean(Convert.ToString(p.value, System.Globalization.CultureInfo.InvariantCulture) ?? "")));

    private static string Clean(string s) => s.Replace('|', ' ').Replace('=', ' ');

    public static Dictionary<string, string> Decode(string data)
    {
        var d = new Dictionary<string, string>();
        foreach (var part in (data ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            int i = part.IndexOf('=');
            if (i > 0) d[part.Substring(0, i)] = part.Substring(i + 1);
        }
        return d;
    }

    public static int Int(Dictionary<string, string> d, string key, int def = 0) =>
        d.TryGetValue(key, out var v) && int.TryParse(v, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : def;

    public static double Num(Dictionary<string, string> d, string key, double def = 0) =>
        d.TryGetValue(key, out var v) && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : def;

    public static long Long(Dictionary<string, string> d, string key, long def = 0) =>
        d.TryGetValue(key, out var v) && long.TryParse(v, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : def;

    /// <summary>Gộp dữ liệu hoàn tác khi hai dòng cùng loại được gộp thành một (cộng điểm hay số tiền).</summary>
    public static string Merge(string kind, string existing, string added)
    {
        var a = Decode(existing); var b = Decode(added);
        switch (kind)
        {
            case UndoKinds.Score:
                return Encode(("farmer", Long(a, "farmer")), ("points", Num(a, "points") + Num(b, "points")));
            case UndoKinds.Money: case UndoKinds.Debt: case UndoKinds.Refund:
                return Encode(("farmer", Long(a, "farmer")), ("amount", Int(a, "amount") + Int(b, "amount")));
            default: return existing;
        }
    }
}
