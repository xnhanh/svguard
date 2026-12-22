using System;
using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>
/// So hai lần chụp thế giới để biết đồ nào vừa rời rương hoặc mặt đất ở mỗi địa điểm.
/// Đây là "nguồn hợp lệ" cho đồ xuất hiện trong túi farmhand (lấy từ rương, nhặt đồ rơi).
/// Lấy cả chồng đồ từ rương được ghép đúng với rương, không bị bắt nhầm.
/// </summary>
public sealed class WorldTracker
{
    private sealed class Credit
    {
        public string Location = "";
        public string Id = "";
        public int Remaining;
        public long Expire;
    }

    private Dictionary<string, Dictionary<string, int>> _previous = new();
    private readonly List<Credit> _credits = new();
    private readonly GuardOptions _o;

    public WorldTracker(GuardOptions options) => _o = options;

    public void Update(WorldSample world, long now)
    {
        var current = new Dictionary<string, Dictionary<string, int>>();
        foreach (var (loc, items) in world.Locations)
        {
            var merged = new Dictionary<string, int>();
            foreach (var (id, n) in items.Containers) merged[id] = merged.GetValueOrDefault(id) + n;
            foreach (var (id, n) in items.Machines) merged[id] = merged.GetValueOrDefault(id) + n;
            foreach (var (id, n) in items.Ground) merged[id] = merged.GetValueOrDefault(id) + n;
            current[loc] = merged;

            // Chỉ so khi địa điểm đã có ảnh chụp lần trước (lần đầu chỉ làm mốc).
            if (!_previous.TryGetValue(loc, out var before)) continue;
            foreach (var (id, was) in before)
            {
                int removed = was - merged.GetValueOrDefault(id);
                if (removed > 0)
                    _credits.Add(new Credit { Location = loc, Id = id, Remaining = removed, Expire = now + _o.CreditTtlTicks });
            }
        }
        _previous = current;
        _credits.RemoveAll(c => c.Expire < now || c.Remaining <= 0);
    }

    /// <summary>Lấy tối đa <paramref name="want"/> món id này vừa rời rương/mặt đất ở các địa điểm cho trước.</summary>
    public int TryConsume(IEnumerable<string> locations, string id, int want, long now)
    {
        int got = 0;
        foreach (var loc in locations)
        {
            foreach (var c in _credits)
            {
                if (got >= want) return got;
                if (c.Remaining <= 0 || c.Expire < now || c.Id != id || c.Location != loc) continue;
                int take = Math.Min(c.Remaining, want - got);
                c.Remaining -= take;
                got += take;
            }
        }
        return got;
    }

    public int PendingCreditCount => _credits.Count;
}
