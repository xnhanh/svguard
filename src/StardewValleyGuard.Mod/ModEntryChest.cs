using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>Đồ cheat chuyển qua rương: ghi nhật ký khi người đó cất đồ dính cheat vào rương, và (tùy chọn) lấy lại khỏi rương.</summary>
internal sealed partial class ModEntry
{
    private readonly Dictionary<long, (int day, int count)> _chestRevertDay = new();

    private void HandleChestDeposits(List<ChestWatcher.Deposit> deposits, long tick)
    {
        foreach (var d in deposits)
        {
            int tainted = _engine.NotifyChestDeposit(d.FarmerId, d.ItemId, d.Count, tick);
            if (tainted <= 0) continue;
            WriteLog($"CHEST-DEPOSIT farmer={d.FarmerId} name={d.FarmerName} item={d.ItemId} count={tainted}/{d.Count} location={d.Location} tile={d.X},{d.Y}");
            Note(EventSeverity.Warning, EventCategory.Caught, d.FarmerId, d.FarmerName,
                $"{d.FarmerName} cất {tainted} × {d.ItemName} (đồ vừa bị báo không rõ nguồn) vào rương ở {d.Location}: đồ cheat chuyển qua rương", $"chest|{d.FarmerId}|{d.ItemId}");
            var o = _config.Detection;
            if (!o.EnableStealthRevert || !o.RevertTaintedChestItems) continue;
            if (_engine.Scorer.GetLevel(d.FarmerId, tick, (int)Game1.stats.DaysPlayed) < o.RevertMinLevel) continue;
            int day = (int)Game1.stats.DaysPlayed;
            _chestRevertDay.TryGetValue(d.FarmerId, out var cnt);
            if (cnt.day != day) cnt = (day, 0);
            if (cnt.count >= Math.Max(1, o.RevertMaxPerFarmerPerDay) * 5) continue;   // chặn hủy hàng loạt nếu bắt nhầm
            _chestRevertDay[d.FarmerId] = (day, cnt.count + 1);
            long delay = new Random().Next(Math.Max(0, o.RevertDelayMinSeconds), Math.Max(o.RevertDelayMinSeconds, o.RevertDelayMaxSeconds) + 1) * 60L;
            _chestReverts.Add((d.FarmerId, d.FarmerName, d.Location, d.X, d.Y, d.ItemId, tainted, tick + delay));
        }
    }

    private void RunChestReverts(long tick)
    {
        foreach (var r in _chestReverts.Where(r => r.due <= tick).ToList())
        {
            _chestReverts.Remove(r);
            var loc = Game1.getLocationFromName(r.loc);
            if (loc == null || !loc.Objects.TryGetValue(new Vector2(r.x, r.y), out var obj) || obj is not Chest chest) continue;
            int removed = 0;
            foreach (var item in chest.Items.Where(i => i != null && i.QualifiedItemId == r.item).ToList())
            {
                int take = Math.Min(item!.Stack, r.count - removed);
                if (take <= 0) break;
                item.Stack -= take;
                removed += take;
                if (item.Stack <= 0) chest.Items.Remove(item);
            }
            chest.clearNulls();
            string display = ItemRegistry.GetDataOrErrorItem(r.item)?.DisplayName ?? r.item;
            if (removed <= 0)
            {
                WriteLog($"CHEST-REVERT farmer={r.farmer} item={r.item} đồ đã bị lấy khỏi rương trước giờ hủy");
                Note(EventSeverity.Info, EventCategory.Action, r.farmer, r.name, $"Đồ cheat {r.name} cất ({display}) đã bị lấy khỏi rương ở {r.loc} trước giờ hủy nên không lấy lại được");
                continue;
            }
            WriteLog($"CHEST-REVERT farmer={r.farmer} name={r.name} item={r.item} count={removed} location={r.loc} tile={r.x},{r.y}");
            Note(EventSeverity.Action, EventCategory.Action, r.farmer, r.name, $"Đã lấy lại {removed} × {display} (đồ cheat {r.name} cất) khỏi rương ở {r.loc}", null,
                UndoKinds.ChestItem, UndoPayload.Encode(("farmer", r.farmer), ("loc", r.loc), ("x", r.x), ("y", r.y), ("item", r.item), ("count", removed)));
        }
    }

    private (bool ok, string msg) UndoChestItem(string name, Dictionary<string, string> d)
    {
        var loc = Game1.getLocationFromName(d.GetValueOrDefault("loc") ?? "");
        int x = UndoPayload.Int(d, "x"), y = UndoPayload.Int(d, "y"), count = UndoPayload.Int(d, "count");
        string itemId = d.GetValueOrDefault("item") ?? "";
        if (loc == null || !loc.Objects.TryGetValue(new Vector2(x, y), out var obj) || obj is not Chest chest) return (false, "Không thấy rương đó nữa (đã dỡ hoặc đổi).");
        var item = ItemRegistry.Create(itemId, count);
        var leftover = chest.addItem(item);
        int left = leftover?.Stack ?? 0;
        string display = ItemRegistry.GetDataOrErrorItem(itemId)?.DisplayName ?? itemId;
        if (left >= count) return (false, "Rương đầy nên không trả lại được.");
        return (true, left > 0 ? $"đã trả {count - left}/{count} × {display} vào rương (rương đầy, còn thiếu {left})" : $"đã trả {count} × {display} vào rương");
    }
}
