using System;

namespace StardewValleyGuard.Core;

public enum RevertKind { Money, Item, QiGems, SkillLevel }

/// <summary>Một thay đổi cần hủy để trả lại đúng phần gian lận (không đụng phần hợp lệ).</summary>
public sealed record RevertAction(RevertKind Kind, string ItemId, int Amount, int Skill, int ToLevel)
{
    public static RevertAction Money(int gold) => new(RevertKind.Money, "", gold, -1, 0);
    public static RevertAction Item(string itemId, int count) => new(RevertKind.Item, itemId, count, -1, 0);
    public static RevertAction QiGems(int count) => new(RevertKind.QiGems, "", count, -1, 0);
    public static RevertAction SkillLevel(int skill, int toLevel, int levels) => new(RevertKind.SkillLevel, "", levels, skill, toLevel);

    public string Describe() => Kind switch
    {
        RevertKind.Money => Loc.T($"tiền {Amount}g", $"money {Amount}g"),
        RevertKind.Item => $"{Amount} × {ItemId}",
        RevertKind.QiGems => Loc.T($"{Amount} Đá quý Qi", $"{Amount} Qi Gems"),
        _ => Loc.T($"kỹ năng {Skill} về cấp {ToLevel}", $"skill {Skill} back to level {ToLevel}"),
    };
}

/// <summary>Việc hủy đã được lên lịch: host thực hiện khi tới <see cref="DueTick"/> (trễ ngẫu nhiên cho tự nhiên).</summary>
public sealed class PlannedRevert
{
    public long FarmerId { get; init; }
    public string FarmerName { get; init; } = "";
    public RevertAction Action { get; init; } = null!;
    public long DueTick { get; init; }
    public string RuleId { get; init; } = "";
}

/// <summary>Một việc hủy đang chờ, dạng ghi ra file để giữ qua lần tắt game. Thời gian còn lại tính bằng tick từ thời điểm ghi.</summary>
public sealed record PendingRevertDto(
    long FarmerId, string FarmerName, string RuleId, RevertKind Kind, string ItemId, int Amount, int Skill, int ToLevel, long RemainingTicks);

/// <summary>Quy tắc host được phép thực hiện việc hủy hay không. Dùng chung cho lớp mod và bộ giả lập để có cùng kết quả.</summary>
public static class RevertPolicy
{
    /// <param name="separateWallet">Ván dùng ví riêng (mỗi người một ví). Ví chung thì trừ tiền một người là cả đội cùng mất.</param>
    /// <param name="companionMod">Có mod đồng hành phía người chơi (chưa làm): chỉ khi đó mới hủy được đồ, Đá quý, cấp kỹ năng.</param>
    public static bool HostCanApply(RevertAction a, bool separateWallet, bool companionMod, out string reason)
    {
        if (a.Kind != RevertKind.Money && !companionMod)
        {
            reason = Loc.T("loại này host không hủy được (gốc Farmer do máy người chơi giữ, host không gửi được thay đổi)", "the host can not revert this kind (the Farmer data is owned by the player's machine, so the host can not send changes)");
            return false;
        }
        if (a.Kind == RevertKind.Money && !separateWallet)
        {
            reason = Loc.T("ví chung: trừ tiền một người là cả đội cùng mất, chỉ cảnh báo và tính điểm", "shared wallet: taking one player's money takes it from the whole team, so it only warns and scores");
            return false;
        }
        reason = "";
        return true;
    }
}

/// <summary>Khoản trừ nợ cần thực hiện: người này vừa có tiền vào và còn nợ do phần gian lận đã bị tiêu mất trước khi hủy.</summary>
public sealed record DebtPayment(long FarmerId, string FarmerName, int Amount, int Keep = 0);

/// <summary>Lãi cuối ngày vừa cộng vào nợ.</summary>
public sealed record DebtInterest(long FarmerId, string FarmerName, int Amount, int Total);

/// <summary>Nợ của một người, dạng ghi ra file.</summary>
public sealed record DebtDto(long FarmerId, string FarmerName, int Amount, int Principal = 0, int Extra = 0);

/// <summary>Một khoản trong ví gom (phát hiện nhỏ chưa đủ để hủy), dạng ghi ra file. Tuổi tính bằng tick từ lúc ghi nhận.</summary>
public sealed record PoolEntryDto(long FarmerId, RevertKind Kind, string ItemId, int Skill, int Amount, double Points, long AgeTicks);

/// <summary>Khoản phạt tiền vừa cộng vào nợ vì cheat di chuyển (để lớp mod ghi log).</summary>
public sealed record MovementFine(long FarmerId, string FarmerName, int Amount, string Reason, int DebtTotal);

/// <summary>Cây lớn giữa ngày ở một địa điểm mà không quy được cho ai (nhiều người hoặc có host ở đó).</summary>
public sealed record CropAlert(string Location, int Count, string What = "cây lớn giữa ngày");

/// <summary>Việc đặt lại giai đoạn lớn của các cây bị cheat cho lớn nhanh (lớp mod thực hiện trên bản đồ host).</summary>
public sealed record CropRevertPlan(long FarmerId, string FarmerName, string Location, int Day, long DueTick, System.Collections.Generic.IReadOnlyList<CropRevertItem> Crops, bool Kill = false);

public sealed record CropRevertItem(int X, int Y, string SeedId, int Phase, int DayOfPhase, bool FullyGrown);

/// <summary>Máy người chơi vừa ghi đè cây đã bị hủy: <paramref name="Consecutive"/> lần liên tiếp, <paramref name="SwitchedToKill"/> khi đã chuyển sang làm héo.</summary>
public sealed record CropOverwriteNote(long FarmerId, string FarmerName, int Consecutive, bool SwitchedToKill);

/// <summary>Một dòng nhật ký sự kiện ở dạng ghi ra file.</summary>
public sealed record EventDto(long Seq, System.DateTime RealTime, int Day, int TimeOfDay, EventSeverity Severity, string Category, long FarmerId, string FarmerName, string Text, int Count, string MergeKey, string UndoKind = "", string UndoData = "", bool Undone = false);

/// <summary>Hạn phạt lên đồ của một người (tới hết ngày game <paramref name="UntilDay"/>), ghi ra file để tắt game không tính lại.</summary>
public sealed record PenaltyDto(long FarmerId, int UntilDay);

/// <summary>Tiền chung (ví chung) tăng <paramref name="Gold"/> mà không ghép được nguồn của ai.</summary>
public sealed record TeamMoneyAlert(int Gold, int Day, int TimeOfDay);
