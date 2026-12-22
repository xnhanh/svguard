using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>
/// Sổ cái của một farmhand. Mỗi lần chụp, biến thay đổi tiền/đồ thành "nguồn" (đồ mất, tiền tiêu, tiền giao hàng)
/// và "khoản chưa giải thích" (tiền tăng, đồ tăng). Khoản nào ghép được nguồn thì xóa; khoản nào quá hạn chờ thì
/// thành <see cref="UnmatchedEvent"/> giao cho các luật.
/// Nguồn và khoản đều có hạn để chịu được độ trễ mạng: đồ và tiền có thể đến ở hai lần chụp khác nhau.
/// </summary>
internal sealed class FarmerLedger
{
    private sealed class ValueCredit
    {
        public double Remaining; // theo "giá trị gốc", chưa nhân hệ số
        public long Expire;
    }

    private sealed class MoneyDebt
    {
        public long Tick;
        public int GameDay, TimeOfDay;
        public double Gold;
    }

    private sealed class ItemDebt
    {
        public long Tick;
        public int GameDay, TimeOfDay;
        public string Id = "", Name = "", Location = "";
        public int Count;
        public double UnitValue;
        public int Category;
        public LocationKind KindNow, KindPrev;
        /// <summary>Giá trị còn chưa giải thích.</summary>
        public double Value;
    }

    private sealed class MailItemCredit
    {
        public string Id = "";
        public int Remaining;
        public long Expire;
    }

    private sealed class GeodeCredit
    {
        public int Units;
        public double Value;
        public long Expire;
    }

    private sealed class GemCredit
    {
        public int Remaining;
        public long Expire;
        public string Source = "";
    }

    private sealed class GemDebt
    {
        public long Tick;
        public int GameDay, TimeOfDay;
        public int Count;
        public string Location = "";
    }

    /// <summary>Id đồ của Đá quý của Qi. Khi nhặt, game cộng thẳng vào Farmer.QiGems nên món này không bao giờ nằm lại trong túi.</summary>
    public const string QiGemItemId = "(O)858";

    private readonly GuardOptions _o;
    private readonly WorldTracker _world;
    private PlayerSample? _prev;

    private readonly List<MailItemCredit> _mailItems = new();   // đồ đính kèm thư vừa mở
    private readonly List<GeodeCredit> _geodeCredits = new(); // geode vừa mất: cho phép nhận khoáng sản/đá/quặng ở bất cứ đâu
    private readonly List<GemCredit> _gemCredits = new();    // đã thấy nguồn hợp lệ (đơn Qi, sự kiện đội) nhưng chưa dùng
    private readonly List<GemDebt> _gemDebts = new();        // Đá quý tăng, chưa giải thích
    private double _gemLootBucket;
    private long _gemLootTick = -1;

    private readonly List<ValueCredit> _lostValue = new();   // giá trị đồ vừa mất (bán, chế tạo)
    private readonly List<ValueCredit> _spent = new();       // tiền vừa tiêu (mua)
    private readonly List<ValueCredit> _payout = new();      // giá trị thùng giao hàng chờ trả cuối ngày
    private readonly List<ValueCredit> _expectedMoneyLoss = new();   // tiền host vừa hủy: không tính là "tiêu"
    private readonly List<MailItemCredit> _expectedItemLoss = new(); // đồ host vừa hủy: không tính là "đổi"
    private readonly List<ValueCredit> _eventItems = new();  // giá trị đồ NPC có thể vừa trao trong một sự kiện cốt truyện
    private int _prevEventsSeen = -1;
    private readonly List<ValueCredit> _orderMoney = new();  // tiền thưởng đơn đặt hàng đặc biệt vừa nhận (host thấy người này rời danh sách tham gia)
    private double _gatherBucket;
    private long _gatherTick = -1;
    private readonly List<MoneyDebt> _moneyDebts = new();
    private readonly List<ItemDebt> _itemDebts = new();

    public FarmerLedger(GuardOptions options, WorldTracker world)
    {
        _o = options;
        _world = world;
    }

    public bool MoneyRuleSkippedForSharedWallet { get; private set; }

    /// <summary>Thùng giao hàng cuối ngày sẽ trả khoảng <paramref name="value"/>; nguồn này sống tới khi sang ngày mới.</summary>
    /// <summary>Thư vừa mở: tiền cộng ngay, đồ đính kèm chờ người chơi bấm lấy.</summary>
    public void AddMailReward(MailReward r, long tick)
    {
        AddOrderMoney(r.Gold, tick);
        foreach (var (id, n) in r.Items)
            _mailItems.Add(new MailItemCredit { Id = id, Remaining = n, Expire = tick + _o.MailItemTtlTicks });
    }

    /// <summary>Rương kho báu câu cá vừa lên: cho phép nhận đồ trong rương (host không thấy được từng món vì rương mở cục bộ).</summary>
    public void AddFishingTreasure(long tick) =>
        _geodeCredits.Add(new GeodeCredit { Units = _o.FishingTreasureUnits, Value = _o.FishingTreasureValue, Expire = tick + _o.FishingTreasureTtlTicks });

    /// <summary>Host thấy người này vừa nhận tiền thưởng <paramref name="gold"/> của một đơn đặt hàng đặc biệt đã xong.</summary>
    /// <summary>Host vừa tự hủy phần gian lận này: lần giảm sắp thấy trong ảnh chụp không phải tiền tiêu hay đồ đổi nên không được thành nguồn hợp lệ.</summary>
    public void ExpectLoss(RevertAction a, long tick)
    {
        long expire = tick + _o.CreditTtlTicks * 2;
        if (a.Kind == RevertKind.Money) _expectedMoneyLoss.Add(new ValueCredit { Remaining = a.Amount, Expire = expire });
        else if (a.Kind == RevertKind.Item) _expectedItemLoss.Add(new MailItemCredit { Id = a.ItemId, Remaining = a.Amount, Expire = expire });
    }

    public void AddOrderMoney(int gold, long tick)
    {
        if (gold > 0) _orderMoney.Add(new ValueCredit { Remaining = gold, Expire = tick + _o.CreditTtlTicks * 2 });
    }

    public void AddPayout(double value) =>
        _payout.Add(new ValueCredit { Remaining = value, Expire = long.MaxValue });

    /// <summary>Host thấy một nguồn Đá quý hợp lệ cho người này; dùng được tới <c>tick + QiGemCreditTtlTicks</c>.</summary>
    public void AddQiGemCredit(int amount, long tick, string source)
    {
        if (amount <= 0) return;
        _gemCredits.Add(new GemCredit { Remaining = amount, Expire = tick + _o.QiGemCreditTtlTicks, Source = source });
    }

    /// <summary>Sang ngày mới: tiền giao hàng còn kịp về thêm ít lâu rồi hết hạn.</summary>
    public void OnDayStarted(long now)
    {
        foreach (var c in _payout) c.Expire = Math.Min(c.Expire, now + 600);
    }

    public List<UnmatchedEvent> Observe(PlayerSample cur)
    {
        var result = new List<UnmatchedEvent>();
        MoneyRuleSkippedForSharedWallet = !cur.SeparateWallet; // theo ảnh chụp mới nhất, đổi ví giữa ván thì tự cập nhật
        var prev = _prev;
        _prev = cur;
        if (prev == null) return result; // lần đầu chỉ làm mốc

        long now = cur.Tick;

        // --- Tiền ---
        if (cur.SeparateWallet && prev.SeparateWallet)
        {
            int dm = cur.Money - prev.Money;
            // Phần giảm do chính host vừa hủy hoặc trừ nợ: khoản mong đợi trừ ra khỏi thay đổi quan sát được. Nếu cộng gộp theo kiểu cũ
            // (chỉ trừ vào phần giảm) thì một khoản tiền vào cùng lúc với việc hủy bị trừ lẫn trong số giảm ròng và biến mất khỏi sổ cái.
            double expectedLoss = _expectedMoneyLoss.Where(c => c.Remaining > 0 && c.Expire >= now).Sum(c => c.Remaining);
            if (expectedLoss > 0)
            {
                foreach (var c in _expectedMoneyLoss) c.Remaining = 0;
                dm += (int)Math.Round(expectedLoss);
            }
            if (dm < 0)
            {
                _spent.Add(new ValueCredit { Remaining = -dm, Expire = now + _o.CreditTtlTicks });
            }
            else if (dm > 0)
                _moneyDebts.Add(new MoneyDebt { Tick = now, GameDay = cur.GameDay, TimeOfDay = cur.TimeOfDay, Gold = dm });
        }
        else if (!cur.SeparateWallet && !prev.SeparateWallet && cur.Money < prev.Money)
        {
            // Ví chung: không biết ai làm tiền tăng nên bỏ qua phần tăng (TeamMoney ở engine xử lý), nhưng tiền chung vừa giảm là tiền tiêu hợp lệ cho đồ mua (đồ này không tạo ra)
            _spent.Add(new ValueCredit { Remaining = prev.Money - cur.Money, Expire = now + _o.CreditTtlTicks });
        }
        // Ví chung (hoặc vừa đổi ví): không biết ai làm tiền tăng, bỏ qua lần so này. Chỉ hỗ trợ đầy đủ ví riêng.

        // --- Sự kiện cốt truyện vừa xem: NPC có thể trao quà hoặc tiền tận tay ---
        if (_o.EnableEventRewardCredit && cur.EventsSeenCount >= 0 && _prevEventsSeen >= 0 && cur.EventsSeenCount > _prevEventsSeen)
        {
            long expireAt = now + Math.Max(1, _o.EventRewardTtlSeconds) * 60L;
            _eventItems.Add(new ValueCredit { Remaining = _o.EventRewardItemValue, Expire = expireAt });
            if (_o.EventRewardMoney > 0) _orderMoney.Add(new ValueCredit { Remaining = _o.EventRewardMoney, Expire = expireAt });
        }
        _prevEventsSeen = cur.EventsSeenCount;

        // --- Đá quý của Qi: chỉ tăng mới xét. Giảm (tiêu ở cửa hàng Qi) bỏ qua hoàn toàn. ---
        int dg = cur.QiGems - prev.QiGems;
        if (dg > 0)
            _gemDebts.Add(new GemDebt { Tick = now, GameDay = cur.GameDay, TimeOfDay = cur.TimeOfDay, Count = dg, Location = cur.Location });

        // --- Đồ ---
        foreach (var id in prev.Items.Keys.Union(cur.Items.Keys))
        {
            prev.Items.TryGetValue(id, out var was);
            cur.Items.TryGetValue(id, out var is_);
            int delta = (is_?.Count ?? 0) - (was?.Count ?? 0);
            if (delta < 0 && was != null)
            {
                int ours = 0;                                          // phần host vừa tự hủy không phải đồ bán hay đổi
                foreach (var e in _expectedItemLoss)
                {
                    if (e.Id != id || e.Remaining <= 0 || e.Expire < now || ours >= -delta) continue;
                    int t = Math.Min(e.Remaining, -delta - ours); e.Remaining -= t; ours += t;
                }
                int real = -delta - ours;
                if (real > 0) _lostValue.Add(new ValueCredit { Remaining = was.UnitValue * real, Expire = now + _o.CreditTtlTicks });
                if (was.IsGeode && real > 0)
                    _geodeCredits.Add(new GeodeCredit
                    {
                        Units = real * _o.GeodeUnitsPerGeode,
                        Value = real * (id.Contains("MysteryBox") ? _o.MysteryBoxValuePerBox : _o.GeodeValuePerGeode),
                        Expire = now + _o.GeodeCreditTtlTicks,
                    });
            }
            else if (delta > 0 && is_ != null)
            {
                _itemDebts.Add(new ItemDebt
                {
                    Tick = now, GameDay = cur.GameDay, TimeOfDay = cur.TimeOfDay,
                    Id = id, Name = is_.Name, Location = cur.Location, KindNow = cur.LocationKind, KindPrev = prev.LocationKind,
                    Count = delta, UnitValue = is_.UnitValue, Category = is_.Category,
                    Value = Math.Max(is_.UnitValue, 0) * delta,
                });
            }
        }

        Reconcile(cur, prev);
        Flush(cur, result);
        _lostValue.RemoveAll(c => c.Remaining <= 0.0001 || c.Expire < now);
        _spent.RemoveAll(c => c.Remaining <= 0.0001 || c.Expire < now);
        _payout.RemoveAll(c => c.Remaining <= 0.0001 || c.Expire < now);
        _orderMoney.RemoveAll(c => c.Remaining <= 0.0001 || c.Expire < now);
        _eventItems.RemoveAll(c => c.Remaining <= 0.0001 || c.Expire < now);
        _gemCredits.RemoveAll(c => c.Remaining <= 0 || c.Expire < now);
        _geodeCredits.RemoveAll(c => c.Units <= 0 || c.Value <= 0 || c.Expire < now);
        _mailItems.RemoveAll(c => c.Remaining <= 0 || c.Expire < now);
        return result;
    }

    private static double Take(List<ValueCredit> pool, double neededRaw, long now)
    {
        double got = 0;
        foreach (var c in pool)
        {
            if (neededRaw - got <= 0) break;
            if (c.Remaining <= 0 || c.Expire < now) continue;
            double t = Math.Min(c.Remaining, neededRaw - got);
            c.Remaining -= t;
            got += t;
        }
        return got;
    }

    /// <summary>Ghép một khoản tiền tăng với các nguồn hợp lệ đang có (thưởng đơn hay sự kiện, tiền giao hàng, đồ vừa bán). Trả về phần chưa giải thích được.</summary>
    internal double ExplainMoney(double gold, long now)
    {
        if (gold <= 0.5) return 0;
        gold -= Take(_orderMoney, gold, now);                                      // tiền thưởng đơn đặt hàng, sự kiện (1:1)
        if (gold <= 0.5) return 0;
        gold -= Take(_payout, gold / _o.PayoutFactor, now) * _o.PayoutFactor;      // tiền giao hàng cuối ngày
        if (gold <= 0.5) return 0;
        gold -= Take(_lostValue, gold / _o.SaleMultiplierMax, now) * _o.SaleMultiplierMax;   // bán đồ
        return gold <= 0.5 ? 0 : gold;
    }

    private void Reconcile(PlayerSample cur, PlayerSample prev)
    {
        long now = cur.Tick;

        foreach (var d in _moneyDebts)
        {
            d.Gold = ExplainMoney(d.Gold, now);
            if (d.Gold <= 0.5) d.Gold = 0;
        }
        _moneyDebts.RemoveAll(d => d.Gold <= 0);

        var locations = new[] { cur.Location, prev.Location }.Distinct().ToArray();
        foreach (var d in _itemDebts)
        {
            if (d.Count <= 0) continue;
            // Lấy từ rương / nhặt đồ rơi
            int fromWorld = _world.TryConsume(locations, d.Id, d.Count, now);
            if (fromWorld > 0)
            {
                d.Count -= fromWorld;
                d.Value = d.UnitValue * d.Count;
            }
            if (d.Count <= 0) continue;
            // Đồ đính kèm thư (đúng id, đúng số)
            foreach (var m in _mailItems)
            {
                if (d.Count <= 0) break;
                if (m.Remaining <= 0 || m.Expire < now || m.Id != d.Id) continue;
                int t = Math.Min(m.Remaining, d.Count);
                m.Remaining -= t; d.Count -= t; d.Value = d.UnitValue * d.Count;
            }
            if (d.Count <= 0) continue;
            // Đập geode (ở Clint hay tự đập): geode vừa mất trong túi cho phép nhận lại khoáng sản/đá/quặng ở bất cứ đâu
            int fromGeode = TakeGeode(d, now);
            if (fromGeode > 0)
            {
                d.Count -= fromGeode;
                d.Value = d.UnitValue * d.Count;
            }
            if (d.Count <= 0) continue;
            // Thu thập tài nguyên (chặt cây, đập đá, hái lượm): hạn mức giá trị theo thời gian, chỉ ở nơi món đó kiếm được
            if (ItemCategories.IsCommon(d.Category) && !_o.ItemWeightOverrides.ContainsKey(d.Id) // đồ hiếm không được coi là thu thập
                && (!_o.GatherAllowanceByLocation
                    || ItemCategories.CanGatherAt(d.Category, d.KindNow) || ItemCategories.CanGatherAt(d.Category, d.KindPrev)))
            {
                double got = TakeGather(d.Value, now);
                Shrink(d, got);
                if (d.Count <= 0) continue;
            }
            // Quà NPC trao trong sự kiện cốt truyện vừa xem (giá trị 1:1)
            Shrink(d, Take(_eventItems, d.Value, now));
            if (d.Count <= 0) continue;
            // Mua: tiền vừa tiêu
            double rawBuy = Take(_spent, d.Value / _o.PurchaseFactor, now);
            Shrink(d, rawBuy * _o.PurchaseFactor);
            if (d.Count <= 0) continue;
            // Đổi từ đồ khác: chế tạo, nấu ăn, tái chế
            double rawEx = Take(_lostValue, d.Value / _o.ExchangeFactor, now);
            Shrink(d, rawEx * _o.ExchangeFactor);
        }
        _itemDebts.RemoveAll(d => d.Count <= 0);

        ReconcileQiGems(cur, prev);
    }

    private void ReconcileQiGems(PlayerSample cur, PlayerSample prev)
    {
        long now = cur.Tick;
        var locations = new[] { cur.Location, prev.Location }.Distinct().ToArray();
        foreach (var d in _gemDebts)
        {
            if (d.Count <= 0) continue;
            // 1. Phần thưởng đơn Qi / sự kiện đội: đúng người (sổ cái riêng), đúng số (chỉ dùng đúng phần còn lại).
            foreach (var c in _gemCredits)
            {
                if (d.Count <= 0) break;
                if (c.Remaining <= 0 || c.Expire < now) continue;
                int t = Math.Min(c.Remaining, d.Count);
                c.Remaining -= t;
                d.Count -= t;
            }
            if (d.Count <= 0) continue;
            // 2. Nhặt Đá quý rơi dưới đất / lấy từ rương ở nơi người này đứng.
            int fromWorld = _world.TryConsume(locations, QiGemItemId, d.Count, now);
            d.Count -= fromWorld;
            if (d.Count <= 0) continue;
            // 3. Hạn mức nhỏ cho đồ rơi bị nhặt ngay giữa hai lần chụp.
            if (LootAllowanceApplies(cur.Location) || LootAllowanceApplies(prev.Location))
                d.Count -= TakeGemLoot(d.Count, now);
        }
        _gemDebts.RemoveAll(d => d.Count <= 0);
    }

    private bool LootAllowanceApplies(string location)
    {
        if (!_o.QiGemLootAllowanceMinesOnly) return true;
        var prefixes = _o.QiGemLootAllowanceLocationPrefixes;
        if (prefixes == null || prefixes.Count == 0) return true;
        return prefixes.Any(p => !string.IsNullOrEmpty(p) && location.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }

    private int TakeGemLoot(int needed, long now)
    {
        if (_o.QiGemLootAllowancePerSecond <= 0 || _o.QiGemLootAllowanceCapacity <= 0) return 0;
        if (_gemLootTick < 0) { _gemLootTick = now; _gemLootBucket = _o.QiGemLootAllowanceCapacity; }
        _gemLootBucket = Math.Min(_o.QiGemLootAllowanceCapacity, _gemLootBucket + (now - _gemLootTick) / 60.0 * _o.QiGemLootAllowancePerSecond);
        _gemLootTick = now;
        int t = (int)Math.Min(Math.Floor(_gemLootBucket + 1e-9), needed);
        _gemLootBucket -= t;
        return Math.Max(0, t);
    }

    /// <summary>Dùng nguồn geode vừa mất cho khoản đồ này: tối đa theo số món và giá trị còn lại của từng nguồn.</summary>
    private int TakeGeode(ItemDebt d, long now)
    {
        int taken = 0;
        foreach (var c in _geodeCredits)
        {
            int want = d.Count - taken;
            if (want <= 0) break;
            if (c.Units <= 0 || c.Value <= 0 || c.Expire < now) continue;
            int byValue = d.UnitValue <= 0 ? want : (int)Math.Floor(c.Value / d.UnitValue + 1e-9);
            int t = Math.Min(Math.Min(want, c.Units), byValue);
            if (t <= 0) continue;
            c.Units -= t;
            c.Value -= t * d.UnitValue;
            taken += t;
        }
        return taken;
    }

    private double TakeGather(double needed, long now)
    {
        if (_o.GatherAllowancePerSecond <= 0) return 0;
        if (_gatherTick < 0) { _gatherTick = now; _gatherBucket = _o.GatherAllowanceCapacity; }
        _gatherBucket = Math.Min(_o.GatherAllowanceCapacity, _gatherBucket + (now - _gatherTick) / 60.0 * _o.GatherAllowancePerSecond);
        _gatherTick = now;
        double t = Math.Min(_gatherBucket, needed);
        _gatherBucket -= t;
        return t;
    }

    private static void Shrink(ItemDebt d, double explainedValue)
    {
        if (explainedValue <= 0) return;
        d.Value = Math.Max(0, d.Value - explainedValue);
        d.Count = d.UnitValue <= 0 ? (d.Value > 0 ? d.Count : 0) : (int)Math.Ceiling(d.Value / d.UnitValue - 1e-9);
        if (d.Count < 0) d.Count = 0;
    }

    private void Flush(PlayerSample cur, List<UnmatchedEvent> result)
    {
        long now = cur.Tick;
        string tried =
            Loc.T($"Nguồn còn lại lúc xét: đồ vừa mất trị giá {_lostValue.Sum(c => c.Remaining):0}, " +
            $"tiền vừa tiêu {_spent.Sum(c => c.Remaining):0}, tiền giao hàng chờ {_payout.Sum(c => c.Remaining):0}.",
            $"Sources left when checked: items just lost worth {_lostValue.Sum(c => c.Remaining):0}, " +
            $"money just spent {_spent.Sum(c => c.Remaining):0}, shipping money waiting {_payout.Sum(c => c.Remaining):0}.");

        foreach (var d in _moneyDebts.Where(d => now - d.Tick >= _o.GraceTicks).ToList())
        {
            _moneyDebts.Remove(d);
            if (d.Gold <= 0) continue;
            result.Add(new UnmatchedMoney
            {
                FarmerId = cur.FarmerId, FarmerName = cur.Name, Tick = d.Tick, GameDay = d.GameDay, TimeOfDay = d.TimeOfDay,
                Gold = (int)Math.Round(d.Gold), SourcesTried = tried,
            });
        }
        foreach (var d in _gemDebts.Where(d => now - d.Tick >= _o.QiGemGraceTicks).ToList())
        {
            _gemDebts.Remove(d);
            if (d.Count <= 0) continue;
            result.Add(new UnmatchedQiGems
            {
                FarmerId = cur.FarmerId, FarmerName = cur.Name, Tick = d.Tick, GameDay = d.GameDay, TimeOfDay = d.TimeOfDay,
                Count = d.Count, Location = d.Location,
                SourcesTried = Loc.T($"Nguồn Đá quý còn lại lúc xét: {_gemCredits.Where(c => c.Remaining > 0 && c.Expire >= now).Sum(c => c.Remaining)} viên chờ ghép.", $"Qi Gem sources left when checked: {_gemCredits.Where(c => c.Remaining > 0 && c.Expire >= now).Sum(c => c.Remaining)} waiting to be matched."),
            });
        }
        foreach (var d in _itemDebts.Where(d => now - d.Tick >= _o.GraceTicks).ToList())
        {
            _itemDebts.Remove(d);
            if (d.Count <= 0) continue;
            result.Add(new UnmatchedItem
            {
                FarmerId = cur.FarmerId, FarmerName = cur.Name, Tick = d.Tick, GameDay = d.GameDay, TimeOfDay = d.TimeOfDay,
                ItemId = d.Id, ItemName = d.Name, Count = d.Count, UnitValue = d.UnitValue, Category = d.Category,
                Location = d.Location, Kind = d.KindNow, SourcesTried = tried,
            });
        }
    }
}
