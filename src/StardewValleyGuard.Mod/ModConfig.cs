using System.Collections.Generic;
using StardewModdingAPI;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

public enum UiLanguage
{
    /// <summary>Tiếng Việt nếu Windows hoặc game dùng tiếng Việt, ngoài ra tiếng Anh.</summary>
    Auto,
    English,
    Vietnamese,
}

public enum GuardMode
{
    /// <summary>Chỉ ghi log và báo lên màn hình host. Mặc định khi cài lần đầu.</summary>
    ReportOnly,
    /// <summary>Như ReportOnly, thêm nhắn cảnh báo riêng cho người chơi từ mức trung bình.</summary>
    Warn,
}

public sealed class ModConfig
{
    public GuardMode Mode { get; set; } = GuardMode.ReportOnly;

    /// <summary>Ngôn ngữ của menu, nhật ký và thông báo.</summary>
    public UiLanguage Language { get; set; } = UiLanguage.Auto;

    /// <summary>Số tick giữa hai lần chụp trạng thái (30 tick ≈ 0,5 giây).</summary>
    public int SnapshotIntervalTicks { get; set; } = 30;

    /// <summary>Báo lên màn hình host khi người chơi vượt lên mức này.</summary>
    public ScoreLevel HudAlertMinLevel { get; set; } = ScoreLevel.Medium;

    /// <summary>Tên hoặc ID người chơi được tin tưởng: không bị theo dõi.</summary>
    public List<string> TrustedPlayers { get; set; } = new();

    /// <summary>Phát hiện dưới số điểm này vẫn được cộng điểm nhưng không ghi log (tránh nhiễu từ đồ giá trị thấp).</summary>
    public double MinPointsToLog { get; set; } = 0.5;

    public bool WriteLogFile { get; set; } = true;

    /// <summary>Chỉ để thử trên một máy: theo dõi cả host, để thử bằng CJB Cheats Menu mà không cần người chơi thứ hai.</summary>
    public bool ObserveHostForTesting { get; set; } = false;

    /// <summary>
    /// Bật (mặc định): cho phép mở menu cài đặt bằng phím MenuKey (` hoặc ~) và đăng ký vào Generic Mod Config Menu nếu có. Tắt: không có phím, không đăng ký.
    /// Đổi được ở đây hoặc bằng lệnh `svguard menu on|off`. Không có GMCM thì không có gì để đăng ký, mod vẫn chạy bình thường.
    /// </summary>
    public bool RegisterConfigMenu { get; set; } = true;

    /// <summary>Phím mở menu cài đặt tự vẽ của mod (mặc định phím ` hoặc ~, cùng một phím). Tên theo SButton của SMAPI.</summary>
    public SButton MenuKey { get; set; } = SButton.OemTilde;

    /// <summary>Phím mở bảng điểm trên màn hình (xem điểm từng người, kick ngay trong game). Tên theo SButton của SMAPI.</summary>
    public SButton ScoreboardKey { get; set; } = SButton.F8;

    /// <summary>Host đọc danh sách mod của người chơi khi họ vào ván và cảnh báo khi thấy mod có vẻ là công cụ cheat.</summary>
    public bool CheckPeerMods { get; set; } = true;

    /// <summary>ID mod (không phân biệt hoa thường) bị đánh dấu là đáng chú ý.</summary>
    public List<string> SuspectModIds { get; set; } = new(ModSuspicion.DefaultIds);

    /// <summary>Phần tên hoặc ID mod bị đánh dấu là đáng chú ý.</summary>
    public List<string> SuspectModNameParts { get; set; } = new(ModSuspicion.DefaultNameParts);

    public GuardOptions Detection { get; set; } = new();

    /// <summary>Chép mọi tùy chọn từ <paramref name="other"/> vào đối tượng này (giữ nguyên Detection: engine đang giữ tham chiếu tới nó).</summary>
    public void CopyFrom(ModConfig other)
    {
        Mode = other.Mode;
        Language = other.Language;
        SnapshotIntervalTicks = other.SnapshotIntervalTicks;
        HudAlertMinLevel = other.HudAlertMinLevel;
        TrustedPlayers = new List<string>(other.TrustedPlayers);
        MinPointsToLog = other.MinPointsToLog;
        WriteLogFile = other.WriteLogFile;
        ObserveHostForTesting = other.ObserveHostForTesting;
        RegisterConfigMenu = other.RegisterConfigMenu;
        MenuKey = other.MenuKey;
        ScoreboardKey = other.ScoreboardKey;
        CheckPeerMods = other.CheckPeerMods;
        SuspectModIds = new List<string>(other.SuspectModIds);
        SuspectModNameParts = new List<string>(other.SuspectModNameParts);
        Detection.CopyFrom(other.Detection);
    }
}
