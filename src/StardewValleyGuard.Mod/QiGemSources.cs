using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using StardewValley;
using StardewValley.SpecialOrders;
using StardewValley.SpecialOrders.Rewards;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Quan sát (không sửa, không chặn) các nguồn Đá quý của Qi hợp lệ trên máy host. Không dùng Harmony.
/// Lý do (đã đọc mã game 1.6.15): <c>GemsReward.Grant()</c> chạy trên máy của chính người nhận thưởng
/// (<c>SpecialOrder.Update</c> dùng <c>Game1.player</c>), nên trên host chỉ thấy lần host tự nhận. Thứ host thấy được
/// của farmhand là <c>SpecialOrder.unclaimedRewards</c> (được đồng bộ): khi farmhand nhận thưởng, ID của họ bị xóa khỏi đó.
/// Sự kiện <c>OnValueRemoved</c> báo ngay lúc host nhận thay đổi, không phụ thuộc nhịp chụp.
/// </summary>
internal sealed class QiGemSources
{
    public readonly record struct Claim(long FarmerId, int Amount, long Tick, string Source);
    public readonly record struct TeamGrant(int Amount, long Tick);
    public readonly record struct MoneyClaim(long FarmerId, int Gold, long Tick, string Source);

    private ConditionalWeakTable<SpecialOrder, object> _hookedOrders = new();
    private FarmerTeam? _hookedTeam;
    private readonly List<Claim> _claims = new();
    private readonly List<TeamGrant> _teamGrants = new();
    private readonly List<MoneyClaim> _moneyClaims = new();

    /// <summary>Quên mọi thứ đã móc (khi tải ván khác hoặc về màn hình chính).</summary>
    public void Reset()
    {
        _hookedOrders = new ConditionalWeakTable<SpecialOrder, object>();
        _hookedTeam = null;
        _claims.Clear();
        _teamGrants.Clear();
        _moneyClaims.Clear();
    }

    /// <summary>Gọi mỗi nhịp chụp trên host: móc các đơn đặc biệt mới và sự kiện Đá quý của đội (mỗi đối tượng chỉ móc một lần).</summary>
    public void Hook()
    {
        var team = Game1.player?.team;
        if (team == null) return;

        if (!ReferenceEquals(team, _hookedTeam))
        {
            team.addQiGemsToTeam.onEvent += OnTeamGems;
            _hookedTeam = team;
        }

        foreach (var order in team.specialOrders)
        {
            if (order == null || _hookedOrders.TryGetValue(order, out _)) continue;
            _hookedOrders.Add(order, new object());
            var o = order;
            o.unclaimedRewards.OnValueRemoved += (farmerId, _) => OnRewardClaimed(o, farmerId);
            // Tiền thưởng đơn: người chơi bấm nhận ở nhật ký, game cộng tiền rồi xóa họ khỏi danh sách tham gia (QuestLog.cs, SpecialOrder.RemoveFromParticipants).
            o.participants.OnValueRemoved += (farmerId, _) => OnParticipantRemoved(o, farmerId);
        }
    }

    private void OnRewardClaimed(SpecialOrder order, long farmerId)
    {
        int gems = order.rewards.OfType<GemsReward>().Sum(r => r.amount.Value);
        if (gems <= 0) return;
        _claims.Add(new Claim(farmerId, gems, Game1.ticks, $"đơn Qi {order.questKey.Value}"));
    }

    private void OnParticipantRemoved(SpecialOrder order, long farmerId)
    {
        if (order.questState.Value != SpecialOrderStatus.Complete) return; // bỏ đơn giữa chừng không có tiền thưởng
        int gold = order.rewards.OfType<MoneyReward>().Sum(r => r.GetRewardMoneyAmount());
        if (gold <= 0) return;
        _moneyClaims.Add(new MoneyClaim(farmerId, gold, Game1.ticks, $"đơn {order.questKey.Value}"));
    }

    private void OnTeamGems(int amount)
    {
        if (amount > 0) _teamGrants.Add(new TeamGrant(amount, Game1.ticks));
    }

    public List<Claim> DrainClaims()
    {
        var copy = _claims.ToList();
        _claims.Clear();
        return copy;
    }

    public List<MoneyClaim> DrainMoneyClaims()
    {
        var copy = _moneyClaims.ToList();
        _moneyClaims.Clear();
        return copy;
    }

    public List<TeamGrant> DrainTeamGrants()
    {
        var copy = _teamGrants.ToList();
        _teamGrants.Clear();
        return copy;
    }
}
