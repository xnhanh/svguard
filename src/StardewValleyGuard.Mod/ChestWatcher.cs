using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Nhận ra người chơi cất đồ vào rương trên bản đồ host: một rương tăng món X, trong khi túi đồ của đúng một người đứng gần nhất (trong 4 ô, không ai gần hơn) giảm
/// đúng món X. Rương nằm trên bản đồ host nên host đọc được nội dung; việc trao tay trực tiếp giữa hai người, rương ở bản đồ không do host giữ, hoặc nhiều người
/// đứng gần nhau thì không xác định chắc được người cất nên bỏ qua.
/// </summary>
internal sealed class ChestWatcher
{
    public sealed record Deposit(long FarmerId, string FarmerName, string Location, int X, int Y, string ItemId, string ItemName, int Count);

    private Dictionary<string, Dictionary<string, int>> _prevChests = new();
    private readonly Dictionary<long, Dictionary<string, int>> _prevItems = new();
    private const double MaxDistanceTiles = 4;

    private static Dictionary<string, int> Count(IEnumerable<Item?> items)
    {
        var d = new Dictionary<string, int>();
        foreach (var it in items)
            if (it != null && it.Stack > 0) d[it.QualifiedItemId] = d.GetValueOrDefault(it.QualifiedItemId) + it.Stack;
        return d;
    }

    public List<Deposit> Poll(IReadOnlyList<(Farmer farmer, PlayerSample sample)> observed, IEnumerable<Farmer> everyone)
    {
        var deposits = new List<Deposit>();
        var all = everyone.ToList();
        var chestsNow = new Dictionary<string, Dictionary<string, int>>();
        var names = new Dictionary<string, string>();

        foreach (var loc in observed.Select(o => o.farmer.currentLocation).Where(l => l != null).Distinct().Cast<GameLocation>())
        {
            foreach (var pair in loc.Objects.Pairs)
            {
                if (pair.Value is not Chest chest) continue;
                string key = $"{loc.NameOrUniqueName}|{(int)pair.Key.X}|{(int)pair.Key.Y}";
                chestsNow[key] = Count(chest.Items);
            }
        }

        foreach (var (farmer, sample) in observed)
        {
            var itemsNow = sample.Items.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
            if (_prevItems.TryGetValue(farmer.UniqueMultiplayerID, out var prevItems) && farmer.currentLocation != null)
            {
                var decrease = new Dictionary<string, int>();
                foreach (var (id, was) in prevItems)
                {
                    int now = itemsNow.GetValueOrDefault(id);
                    if (now < was) decrease[id] = was - now;
                }
                if (decrease.Count > 0)
                {
                    string locName = farmer.currentLocation.NameOrUniqueName;
                    foreach (var (key, cur) in chestsNow)
                    {
                        if (!key.StartsWith(locName + "|", StringComparison.Ordinal) || !_prevChests.TryGetValue(key, out var before)) continue;
                        var parts = key.Split('|');
                        int cx = int.Parse(parts[^2]), cy = int.Parse(parts[^1]);
                        var tile = new Vector2(cx, cy);
                        double mine = Vector2.Distance(farmer.Tile, tile);
                        if (mine > MaxDistanceTiles) continue;
                        // Người khác (kể cả host) đứng gần rương hơn hay ngang: không chắc ai cất, bỏ qua
                        if (all.Any(o => o.UniqueMultiplayerID != farmer.UniqueMultiplayerID && o.currentLocation == farmer.currentLocation && Vector2.Distance(o.Tile, tile) <= mine + 0.5)) continue;
                        foreach (var id in decrease.Keys.ToList())
                        {
                            int inc = cur.GetValueOrDefault(id) - before.GetValueOrDefault(id);
                            int used = Math.Min(inc, decrease[id]);
                            if (used <= 0) continue;
                            decrease[id] -= used;
                            string display = ItemRegistry.GetDataOrErrorItem(id)?.DisplayName ?? id;
                            deposits.Add(new Deposit(farmer.UniqueMultiplayerID, farmer.Name, locName, cx, cy, id, display, used));
                        }
                    }
                }
            }
            _prevItems[farmer.UniqueMultiplayerID] = itemsNow;
        }
        _prevChests = chestsNow;
        return deposits;
    }

    public void Forget(long farmerId) => _prevItems.Remove(farmerId);
}
