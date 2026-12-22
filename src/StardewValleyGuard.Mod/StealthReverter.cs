using System;
using StardewValley;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Thực hiện việc hủy ngầm trên máy host (tùy chọn, mặc định tắt). **Chỉ tiền, và chỉ khi ván dùng ví riêng.**
/// Lý do (đã đọc mã game 1.6.15): <c>Multiplayer.broadcastFarmerDeltas</c> chỉ gửi thay đổi của chính farmer của máy đó, nên host sửa túi đồ,
/// <c>netQiGems</c> hay cấp kỹ năng của farmhand chỉ sửa bản sao trên host. Còn tiền (ví riêng) nằm trong gốc đội: <c>team.individualMoney</c>
/// là <c>NetIntDelta</c> nên <c>team.AddIndividualMoney</c> tới được máy farmhand (chính game dùng cách này, ví dụ ManorHouse.cs).
/// Ví chung thì trừ tiền của một người là cả đội cùng mất, nên không hủy.
/// </summary>
internal static class StealthReverter
{
    public static bool CanApply(PlannedRevert plan, out string reason) =>
        RevertPolicy.HostCanApply(plan.Action, Game1.player.team.useSeparateWallets.Value, companionMod: false, out reason);

    /// <summary>Trả về phần đã hủy thật (có thể ít hơn đề nghị nếu người chơi đã tiêu bớt), hoặc null nếu không làm gì.</summary>
    public static RevertAction? Apply(PlannedRevert plan, Farmer f)
    {
        if (!CanApply(plan, out _)) return null;
        var a = plan.Action;
        int take = Math.Min(a.Amount, f.Money);
        if (take <= 0) return null;
        Game1.player.team.AddIndividualMoney(f, -take);
        return a with { Amount = take };
    }
}
