using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>
/// Túi đồ chỉ to ra ở tiệm Pierre: 12 lên 24 giá 2.000g, 24 lên 36 giá 10.000g (GameLocation.cs, hành động "Backpack_Purchase").
/// Túi to ra mà tiền không giảm đúng số đó trong vài chục giây trước là cheat (menu cheat, mod đổi cỡ túi).
/// </summary>
internal sealed class BackpackTracker
{
    private readonly GuardOptions _o;
    private int _prevMax = -1;
    private readonly Queue<(long tick, int money)> _money = new();

    public BackpackTracker(GuardOptions o) => _o = o;

    public static int PriceFor(int fromSize, int toSize) => fromSize == 12 && toSize == 24 ? 2000 : fromSize == 24 && toSize == 36 ? 10000 : -1;

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (cur.MaxItems < 0) { _prevMax = -1; return found; }
        _money.Enqueue((cur.Tick, cur.Money));
        while (_money.Count > 0 && cur.Tick - _money.Peek().tick > _o.BackpackPriceWindowSeconds * 60L) _money.Dequeue();
        int prev = _prevMax;
        _prevMax = cur.MaxItems;
        if (prev < 0 || cur.MaxItems <= prev) return found;
        int price = PriceFor(prev, cur.MaxItems);
        int drop = _money.Max(m => m.money) - cur.Money;
        if (price > 0 && drop >= price * 0.95) return found;   // đã trả đúng giá ở Pierre
        found.Add(FindingFactory.Make("tui-do", cur, _o.BackpackPoints,
            Loc.T($"{cur.Name}: túi đồ to ra từ {prev} lên {cur.MaxItems} ô không qua Pierre", $"{cur.Name}: backpack grew from {prev} to {cur.MaxItems} slots without Pierre"),
            Loc.T($"Túi đồ của {cur.Name} to ra từ {prev} lên {cur.MaxItems} ô" + (price > 0 ? $" mà tiền chỉ giảm {Math.Max(0, drop):N0}g trong {_o.BackpackPriceWindowSeconds} giây trước (Pierre lấy {price:N0}g)." : " (Pierre chỉ nâng 12 lên 24 hoặc 24 lên 36).") +
            " Túi chỉ to ra khi mua ở tiệm Pierre. Có thể là menu cheat đổi cỡ túi.",
            $"{cur.Name}'s backpack grew from {prev} to {cur.MaxItems} slots" + (price > 0 ? $" while money only dropped {Math.Max(0, drop):N0}g in the previous {_o.BackpackPriceWindowSeconds} seconds (Pierre charges {price:N0}g)." : " (Pierre only upgrades 12 to 24 or 24 to 36).") +
            " The backpack only grows when bought at Pierre's shop. Possibly a backpack size cheat menu."), fineable: true));
        return found;
    }
}

/// <summary>
/// Nâng cấp nhà chỉ qua Robin: trả tiền và gỗ, đặt <c>daysUntilHouseUpgrade</c> = 3, giảm mỗi đêm và lên cấp khi hết (Farmer.cs, GameLocation.houseUpgradeAccept).
/// Cấp nhà tăng mà chưa từng thấy đơn đặt đang chờ thì không qua Robin.
/// </summary>
internal sealed class HouseUpgradeTracker
{
    private readonly GuardOptions _o;
    private int _prevLevel = -1;
    private bool _pending;

    public HouseUpgradeTracker(GuardOptions o) => _o = o;

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (cur.HouseUpgradeLevel < 0) { _prevLevel = -1; return found; }
        if (cur.DaysUntilHouseUpgrade > 0) _pending = true;
        int prev = _prevLevel;
        _prevLevel = cur.HouseUpgradeLevel;
        if (prev < 0 || cur.HouseUpgradeLevel <= prev) return found;
        bool legit = _pending && cur.HouseUpgradeLevel == prev + 1;
        _pending = false;
        if (legit) return found;
        found.Add(FindingFactory.Make("nang-nha", cur, _o.HouseUpgradePoints,
            Loc.T($"{cur.Name}: nhà lên cấp {cur.HouseUpgradeLevel} không qua Robin", $"{cur.Name}: house reached level {cur.HouseUpgradeLevel} without Robin"),
            Loc.T($"Nhà của {cur.Name} lên từ cấp {prev} lên cấp {cur.HouseUpgradeLevel} mà không có đơn nâng cấp nào đang chờ ở Robin (Robin lấy tiền và gỗ, đợi 3 đêm). Có thể là menu cheat đổi cấp nhà.",
            $"{cur.Name}'s house went from level {prev} to level {cur.HouseUpgradeLevel} with no pending upgrade order at Robin (Robin takes money and wood and waits 3 nights). Possibly a house level cheat menu."), fineable: true));
        return found;
    }
}
