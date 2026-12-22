using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Tools;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Quan sát (chỉ đọc) ba nguồn đồ và tiền hợp lệ sinh ra trên máy của chính người chơi, qua các trường Farmer đồng bộ về host:
/// tiền thưởng nhiệm vụ thường (<c>Quest.moneyReward</c> về 0 khi nhận), thư có tiền hoặc đồ đính kèm (khóa rời <c>Farmer.mailbox</c>,
/// đọc nội dung từ <c>Data/Mail</c>), rương kho báu câu cá (<c>FishingRod.treasureCaught</c> trên cần câu đồng bộ của họ).
/// Lần đọc đầu của mỗi người chỉ làm mốc, không ghi nguồn.
/// </summary>
internal sealed class PlayerSourceWatcher
{
    private sealed class State
    {
        public Dictionary<string, int> Quests = new();   // id nhiệm vụ → tiền thưởng chưa nhận
        public List<string> Mailbox = new();
        public bool TreasureCaught;
    }

    private readonly Dictionary<long, State> _states = new();

    public void Reset() => _states.Clear();
    public void Forget(long farmerId) => _states.Remove(farmerId);

    /// <summary>Gọi mỗi nhịp chụp, trước khi đẩy ảnh chụp vào engine. <paramref name="log"/> nhận một dòng mô tả mỗi nguồn ghi được.</summary>
    public void Poll(IEnumerable<Farmer> farmers, GuardEngine engine, long tick, Action<Farmer, string> log)
    {
        foreach (var f in farmers)
        {
            bool first = !_states.TryGetValue(f.UniqueMultiplayerID, out var prev);
            var cur = Read(f);
            _states[f.UniqueMultiplayerID] = cur;
            if (first) continue;

            // Nhiệm vụ thường: tiền thưởng chưa nhận về 0 (hoặc nhiệm vụ biến mất) nghĩa là vừa nhận
            foreach (var (id, gold) in prev!.Quests)
            {
                if (gold <= 0) continue;
                if (cur.Quests.TryGetValue(id, out var now) && now > 0) continue;
                engine.NotifyQuestMoney(f.UniqueMultiplayerID, gold, tick);
                log(f, $"+{gold}g tiền thưởng nhiệm vụ {id}");
            }

            // Thư: khóa rời hộp thư là thư vừa được mở
            var remaining = new List<string>(cur.Mailbox);
            foreach (var key in prev.Mailbox)
            {
                if (remaining.Remove(key)) continue;
                var reward = MailRewards.Parse(DataLoader.Mail(Game1.content).GetValueOrDefault(key));
                if (reward.IsEmpty) continue;
                engine.NotifyMailReward(f.UniqueMultiplayerID, reward, tick);
                log(f, $"thư {key}: +{reward.Gold}g, {reward.Items.Count} món đính kèm");
            }

            // Rương kho báu câu cá: cờ treasureCaught chuyển từ false sang true
            if (cur.TreasureCaught && !prev.TreasureCaught)
            {
                engine.NotifyFishingTreasure(f.UniqueMultiplayerID, tick);
                log(f, "rương kho báu câu cá");
            }
        }
    }

    private static State Read(Farmer f)
    {
        var s = new State { Mailbox = f.mailbox.ToList() };
        foreach (var q in f.questLog)
        {
            if (q == null) continue;
            string key = q.id.Value ?? q.questTitle ?? "?";
            if (s.Quests.TryGetValue(key, out var existing)) key += "#" + existing; // trùng id: tách ra để không lẫn
            s.Quests[key] = q.moneyReward.Value;
        }
        s.TreasureCaught = f.CurrentTool is FishingRod rod && rod.treasureCaught;
        return s;
    }
}
