using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>
/// Kiểm tra mỗi luật đang bật có đọc được dữ liệu cần thiết của một người chơi không. Khi lớp mod không đọc được một trường (game đổi cấu trúc, mod khác can thiệp,
/// người chơi dùng bản game khác), luật tương ứng im lặng không chạy; kết quả ở đây cho <c>svguard doctor</c> và cảnh báo lúc người chơi vào ván.
/// </summary>
public static class DataHealth
{
    /// <param name="Rule">Mã luật bị ảnh hưởng.</param>
    /// <param name="Reason">Vì sao không chạy được.</param>
    /// <param name="Fatal">true: luật hoàn toàn không chạy; false: chạy kém đi hoặc chỉ là lưu ý.</param>
    public sealed record Issue(string Rule, string Reason, bool Fatal);

    public static List<Issue> Evaluate(PlayerSample s, GuardOptions o)
    {
        var l = new List<Issue>();
        void Need(bool enabled, bool ok, string rule, string reason) { if (enabled && !ok) l.Add(new Issue(rule, reason, true)); }
        Need(o.EnableMovementRule, s.HasPosition, "di-chuyen", "không đọc được vị trí hoặc địa điểm");
        Need(o.EnableMovementRule && o.EnableBuffSpeedRule, s.HasBuffInfo, "di-chuyen (buff tốc độ)", "không đọc được buff đã đồng bộ (trường CombinedEffects hay AppliedBuffIds)");
        Need(o.EnableSkillRule, s.SkillLevels.Count >= 5 && s.SkillXp.Count >= 5, "ky-nang", "không đọc được cấp hay kinh nghiệm kỹ năng");
        Need(o.EnableEnergyRule, s.HasEnergyInfo, "nang-luong", "không đọc được năng lượng (netStamina) hay buff năng lượng tối đa");
        Need(o.EnableFriendshipRule, s.HasFriendshipInfo, "than-thiet", "không đọc được friendshipData");
        Need(o.EnableToolUpgradeRule, s.HasToolInfo, "nang-cap-cong-cu", "không đọc được công cụ trong túi hay toolBeingUpgraded");
        Need(o.EnableProfessionRule, s.HasProfessionInfo && s.SkillLevels.Count >= 5, "nghe-sai", "không đọc được nghề hay cấp kỹ năng");
        Need(o.EnableBackpackRule, s.MaxItems >= 0, "tui-do", "không đọc được maxItems (cỡ túi đồ)");
        Need(o.EnableHouseUpgradeRule, s.HouseUpgradeLevel >= 0, "nang-nha", "không đọc được houseUpgradeLevel (cấp nhà)");
        if (o.EnableEventRewardCredit && s.EventsSeenCount < 0)
            l.Add(new Issue("tao-do (quà NPC)", "không đọc được eventsSeen nên không có hạn mức cho quà NPC trao trong sự kiện", false));
        if (!s.SeparateWallet && o.EnableMoneyCreationRule)
            l.Add(new Issue("tao-tien", "ván đang dùng ví chung: luật tiền theo từng người không chạy (chỉ cảnh báo tiền chung tăng không rõ nguồn)", false));
        if (s.Items.Count == 0 && (o.EnableItemCreationRule || o.EnableMoneyCreationRule))
            l.Add(new Issue("tao-do", "túi đồ trống hoặc không đọc được (bình thường nếu người chơi mới vào)", false));
        return l;
    }
}

/// <summary>
/// Quyết định lúc nào kết luận "không đọc được dữ liệu" của một người mới vào ván. Người chơi vào ván mất nhiều giây tải (địa điểm chưa có, dữ liệu chưa tới host),
/// nên đồng hồ chờ chỉ bắt đầu khi họ đã có địa điểm; sau đó đọc đủ thì báo ổn ngay, còn thiếu thì chờ thêm <see cref="GraceTicks"/> rồi mới cảnh báo.
/// </summary>
public sealed class HealthMonitor
{
    public const int GraceTicks = 600;   // 10 giây

    private readonly Dictionary<long, long> _firstLoaded = new();
    private readonly HashSet<long> _done = new();

    /// <summary>null: chưa kết luận (người chơi chưa tải xong hay còn trong thời gian chờ). Ngược lại: danh sách luật không chạy được (rỗng là đọc đủ), kết luận cuối cùng cho lần vào ván này.</summary>
    public List<DataHealth.Issue>? Check(PlayerSample s, GuardOptions o)
    {
        if (_done.Contains(s.FarmerId)) return null;
        if (!s.HasPosition) { _firstLoaded.Remove(s.FarmerId); return null; }   // chưa có địa điểm: còn đang tải vào ván
        if (!_firstLoaded.TryGetValue(s.FarmerId, out var first)) _firstLoaded[s.FarmerId] = first = s.Tick;
        var fatal = DataHealth.Evaluate(s, o).Where(i => i.Fatal).ToList();
        if (fatal.Count == 0) { _done.Add(s.FarmerId); return fatal; }
        if (s.Tick - first < GraceTicks) return null;
        _done.Add(s.FarmerId);
        return fatal;
    }

    /// <summary>Người này rời ván: lần vào lại sẽ được kiểm tra lại.</summary>
    public void Forget(long farmerId) { _done.Remove(farmerId); _firstLoaded.Remove(farmerId); }
}
