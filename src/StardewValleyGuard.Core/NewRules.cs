using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>
/// Năng lượng vô hạn: dùng rìu, cuốc chim, cuốc hay bình tưới tốn ít nhất 1 năng lượng mỗi lần (2 x sức mạnh trừ 0,1 x cấp kỹ năng), không hồi
/// lại giữa chừng. Nên nhiều lần chụp liên tiếp đang dùng công cụ mà năng lượng vẫn đầy là bất thường. Ngoại lệ (công cụ Hiệu quả, buff Tượng Phước Lành,
/// bình tưới rỗng) do lớp mod loại trước khi báo <see cref="PlayerSample.UsingStaminaTool"/>. Máu không đồng bộ nên không kiểm tra.
/// </summary>
internal sealed class EnergyTracker
{
    private readonly GuardOptions _o;
    private int _streak;

    public EnergyTracker(GuardOptions o) => _o = o;

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (!cur.HasEnergyInfo || cur.MaxStamina <= 0) { _streak = 0; return found; }
        bool full = cur.Stamina >= cur.MaxStamina - 0.01f;
        if (!full) { _streak = 0; return found; }                  // năng lượng đã tụt: dùng công cụ đúng như bình thường
        if (cur.UsingStaminaTool && ++_streak >= Math.Max(2, _o.EnergyStreak))
        {
            _streak = 0;
            found.Add(FindingFactory.Make("nang-luong", cur, _o.EnergyPoints,
                Loc.T($"{cur.Name}: dùng công cụ mà năng lượng không giảm", $"{cur.Name}: used tools without losing energy"),
                Loc.T($"{cur.Name} đang dùng công cụ tốn năng lượng trong {_o.EnergyStreak} lần chụp liên tiếp mà năng lượng vẫn đầy ({cur.Stamina:0}/{cur.MaxStamina:0}). " +
                "Mỗi lần dùng tốn ít nhất 1 năng lượng và không tự hồi. Có thể là menu cheat năng lượng vô hạn.",
                $"{cur.Name} used energy-costing tools for {_o.EnergyStreak} samples in a row while energy stayed full ({cur.Stamina:0}/{cur.MaxStamina:0}). " +
                "Each use costs at least 1 energy and it does not regenerate on its own. Possibly an infinite energy cheat menu."), fineable: true));
        }
        return found;
    }
}

/// <summary>
/// Thân thiết NPC: điểm quan hệ chỉ tăng nhờ quà (tối đa khoảng 960), trò chuyện (20), sự kiện và nhiệm vụ (khoảng 250). Tăng vọt một NPC, tăng
/// nhiều NPC cùng lúc hoặc tổng tăng trong ngày quá lớn là bất thường. Điểm của người chơi nằm trên máy họ nên host chỉ phát hiện, không hủy được.
/// </summary>
internal sealed class FriendshipTracker
{
    private readonly GuardOptions _o;
    private Dictionary<string, int>? _prev;
    private int _day = -1;
    private readonly Dictionary<string, int> _gainToday = new();
    private readonly HashSet<string> _dayFlagged = new();

    public FriendshipTracker(GuardOptions o) => _o = o;

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (!cur.HasFriendshipInfo) { _prev = null; return found; }
        if (cur.GameDay != _day) { _day = cur.GameDay; _gainToday.Clear(); _dayFlagged.Clear(); }
        var now = new Dictionary<string, int>(cur.Friendship);
        var prev = _prev;
        _prev = now;
        if (prev == null) return found;                            // lần chụp đầu: làm mốc

        var gains = new List<(string npc, int gain)>();
        foreach (var (npc, points) in now)
        {
            int before = prev.TryGetValue(npc, out var p) ? p : 0;
            if (points > before) gains.Add((npc, points - before));
        }

        foreach (var (npc, gain) in gains)
        {
            _gainToday[npc] = _gainToday.GetValueOrDefault(npc) + gain;
            if (gain > _o.FriendshipJumpMax)
            {
                found.Add(FindingFactory.Make("than-thiet", cur, _o.FriendshipPoints,
                    Loc.T($"{cur.Name}: thân thiết với {npc} tăng vọt {gain} điểm", $"{cur.Name}: friendship with {npc} jumped by {gain} points"),
                    Loc.T($"Điểm thân thiết của {cur.Name} với {npc} tăng {gain} điểm ({gain / 250.0:0.#} tim) giữa hai lần chụp, vượt mức {_o.FriendshipJumpMax} " +
                    "(quà sinh nhật được yêu thích tối đa khoảng 960). Có thể là menu cheat đặt tim.",
                    $"{cur.Name}'s friendship with {npc} rose by {gain} points ({gain / 250.0:0.#} hearts) between two samples, above the limit of {_o.FriendshipJumpMax} " +
                    "(a loved birthday gift is worth about 960 at most). Possibly a cheat menu setting hearts."), fineable: true));
                _dayFlagged.Add(npc);
            }
            else if (_gainToday[npc] > _o.FriendshipDayMax && _dayFlagged.Add(npc))
            {
                found.Add(FindingFactory.Make("than-thiet", cur, _o.FriendshipPoints,
                    Loc.T($"{cur.Name}: thân thiết với {npc} tăng {_gainToday[npc]} điểm trong một ngày", $"{cur.Name}: friendship with {npc} rose by {_gainToday[npc]} points in one day"),
                    Loc.T($"Tổng điểm thân thiết của {cur.Name} với {npc} tăng {_gainToday[npc]} điểm trong ngày {_day}, vượt mức {_o.FriendshipDayMax}. Có thể là menu cheat đặt tim.",
                    $"{cur.Name}'s total friendship with {npc} rose by {_gainToday[npc]} points on day {_day}, above the limit of {_o.FriendshipDayMax}. Possibly a cheat menu setting hearts."), fineable: true));
            }
        }

        var many = gains.Where(g => g.gain >= _o.FriendshipManyNpcMin).ToList();
        if (many.Count >= Math.Max(2, _o.FriendshipManyNpcCount) && many.Any(g => !_dayFlagged.Contains(g.npc + "#many")))
        {
            foreach (var g in many) _dayFlagged.Add(g.npc + "#many");
            found.Add(FindingFactory.Make("than-thiet", cur, _o.FriendshipPoints,
                Loc.T($"{cur.Name}: thân thiết tăng với {many.Count} NPC cùng lúc", $"{cur.Name}: friendship rose with {many.Count} villagers at once"),
                Loc.T($"Điểm thân thiết của {cur.Name} tăng từ {_o.FriendshipManyNpcMin} điểm trở lên với {many.Count} NPC trong cùng một khoảng chụp ({string.Join(", ", many.Select(g => g.npc))}). " +
                "Có thể là menu cheat đặt tim hàng loạt.",
                $"{cur.Name}'s friendship rose by {_o.FriendshipManyNpcMin} points or more with {many.Count} villagers in the same sample ({string.Join(", ", many.Select(g => g.npc))}). " +
                "Possibly a cheat menu setting hearts in bulk."), fineable: true));
        }
        return found;
    }
}

/// <summary>
/// Cây lớn nhanh: giai đoạn lớn của cây (currentPhase, dayOfCurrentPhase) chỉ đổi lúc qua ngày (Crop.newDay) hoặc do sự kiện tiên đêm; giữa ngày chỉ
/// đổi khi thu hoạch cây mọc lại (lúc đó cây đã lớn hẳn). Cây lớn thêm giữa ngày là bất thường. Cây nằm trên bản đồ host nên đọc được; người đứng một
/// mình ở địa điểm đó bị tính điểm, nhiều người hay có host thì chỉ cảnh báo vì không rõ ai.
/// </summary>
internal sealed class CropGrowthMonitor
{
    private readonly GuardOptions _o;
    private Dictionary<(string loc, int x, int y), CropState> _prev = new();
    private int _day = -1;
    private readonly Dictionary<(string loc, int x, int y), (long tick, CropState cheated)> _revertedAt = new();

    public CropGrowthMonitor(GuardOptions o) => _o = o;

    /// <summary>Qua ngày hay đang chuyển ngày: bỏ mốc cũ vì cây vừa lớn hợp lệ.</summary>
    public void NewDay() { _prev = new(); _day = -1; _revertedAt.Clear(); }

    /// <summary>Đã đặt lại giai đoạn lớn của cây này: nếu nó lại lớn trong thời gian ngắn thì máy người chơi đang ghi đè (hủy vô tác dụng).</summary>
    /// <summary>Đặt lại mốc so sánh của một cây (host vừa tự đổi trạng thái cây, ví dụ hoàn tác): lần chụp tới không tính là cây lớn bất thường.</summary>
    public void Rebase(string loc, int x, int y, CropState state) => _prev[(loc, x, y)] = state;

    public void NoteReverted(string loc, int x, int y, long tick, CropState? revertedTo = null)
    {
        // Trạng thái bị cheat chính là mốc đã quan sát gần nhất: nếu cây quay lại đúng trạng thái đó ngay sau khi hủy thì máy người chơi đã ghi đè.
        if (_prev.TryGetValue((loc, x, y), out var cheated)) _revertedAt[(loc, x, y)] = (tick, cheated);
        // Mốc so sánh giờ là trạng thái vừa đặt lại: nếu lần chụp tới cây lại ở trạng thái cheat thì đó là tăng trưởng mới (cheat lại hoặc máy người chơi ghi đè), không phải đứng yên.
        if (revertedTo != null) _prev[(loc, x, y)] = revertedTo;
    }

    public sealed record Changed(int X, int Y, CropState Before);

    public sealed record Hit(string Location, int Count, IReadOnlyList<long> Blame, IReadOnlyList<Changed> Crops, int OverwrittenAfterRevert);

    public List<Hit> Update(WorldSample world, int gameDay, long tick)
    {
        var hits = new List<Hit>();
        var now = new Dictionary<(string, int, int), CropState>();
        bool sameDay = gameDay == _day;
        foreach (var (loc, crops) in world.Crops)
        {
            var changed = new List<Changed>();
            int overwritten = 0;
            foreach (var c in crops)
            {
                var key = (loc, c.X, c.Y);
                now[key] = c;
                if (!sameDay || !_prev.TryGetValue(key, out var p)) continue;
                if (p.SeedId != c.SeedId || c.Dead || p.Dead) continue;
                // Thu hoạch cây mọc lại làm cây thành fullyGrown và đặt lại dayOfCurrentPhase: hợp lệ. Chỉ tính khi giai đoạn tăng, hoặc ngày trong giai đoạn tăng ở cây chưa lớn hẳn.
                bool grew = c.Phase > p.Phase || (!c.FullyGrown && !p.FullyGrown && c.Phase == p.Phase && c.DayOfPhase > p.DayOfPhase);
                if (!grew) continue;
                changed.Add(new Changed(c.X, c.Y, p));
                if (_revertedAt.TryGetValue(key, out var rt) && tick - rt.tick <= Math.Max(1, _o.RevertIneffectiveWindowSeconds) * 60L
                    && (c.Phase > rt.cheated.Phase || (c.Phase == rt.cheated.Phase && c.DayOfPhase >= rt.cheated.DayOfPhase))) overwritten++;   // quay lại đúng trạng thái cheat ngay sau khi hủy
            }
            if (changed.Count == 0) continue;
            var presence = world.CropPresence.TryGetValue(loc, out var pr) ? pr : null;
            var blame = presence is { OtherPresent: false, Observed.Count: 1 } ? presence.Observed.ToList() : new List<long>();
            hits.Add(new Hit(loc, changed.Count, blame, changed, overwritten));
        }
        _prev = now;
        _day = gameDay;
        return hits;
    }
}

/// <summary>
/// Nâng cấp công cụ tức thì: từ game 1.6 mỗi cấp công cụ là một mã riêng ((T)Axe, (T)CopperAxe, (T)SteelAxe, (T)GoldAxe, (T)IridiumAxe...). Công cụ cấp cao hơn mọi cấp đã thấy
/// chỉ xuất hiện hợp lệ khi Clint trả (toolBeingUpgraded đã có công cụ đó vài ngày trước). Công cụ cấp cao hơn xuất hiện mà không qua Clint là bất thường.
/// Lưu ý: người chơi chuyển công cụ đã nâng cấp cho nhau qua rương cũng giống vậy nên chỉ cộng điểm vừa phải.
/// </summary>
internal sealed class ToolUpgradeTracker
{
    private static readonly string[] Bases = { "WateringCan", "Pickaxe", "Axe", "Hoe", "Pan" };
    private static readonly string[] Tiers = { "", "Copper", "Steel", "Gold", "Iridium" };

    private readonly GuardOptions _o;
    private readonly Dictionary<string, int> _maxTier = new();
    private (string id, string baseName, int tier, long tick)? _pendingMemory;
    private bool _baselined;

    public ToolUpgradeTracker(GuardOptions o) => _o = o;

    /// <summary>Tách mã công cụ thành loại và cấp. Mã lạ trả về null.</summary>
    public static (string baseName, int tier)? Parse(string id)
    {
        if (!id.StartsWith("(T)", StringComparison.Ordinal)) return null;
        string name = id.Substring(3);
        foreach (var b in Bases)
            for (int t = 0; t < Tiers.Length; t++)
                if (name == Tiers[t] + b) return (b, t);
        return null;
    }

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (!cur.HasToolInfo) return found;
        if (cur.PendingToolId.Length > 0 && Parse(cur.PendingToolId) is { } pend)
            _pendingMemory = (cur.PendingToolId, pend.baseName, pend.tier, cur.Tick);
        var tiersNow = new Dictionary<string, int>();
        foreach (var id in cur.ToolIds)
            if (Parse(id) is { } p && (!tiersNow.TryGetValue(p.baseName, out var t) || p.tier > t)) tiersNow[p.baseName] = p.tier;

        if (!_baselined)
        {
            foreach (var (b, t) in tiersNow) _maxTier[b] = t;
            _baselined = true;
            return found;
        }
        foreach (var (b, t) in tiersNow)
        {
            int before = _maxTier.GetValueOrDefault(b, 0);
            if (t <= before) continue;
            _maxTier[b] = t;
            bool explained = _pendingMemory is { } m && m.baseName == b && m.tier >= t && cur.Tick - m.tick <= 3600;
            if (explained) { _pendingMemory = null; continue; }
            found.Add(FindingFactory.Make("nang-cap-cong-cu", cur, _o.ToolUpgradePoints,
                Loc.T($"{cur.Name}: công cụ {b} lên cấp {t} không qua Clint", $"{cur.Name}: tool {b} reached tier {t} without Clint"),
                Loc.T($"{cur.Name} có {b} cấp {t} ({Tiers[t]}{b}) trong túi đồ trong khi trước đó chỉ có cấp {before}, và Clint không có công cụ này đang nâng cấp cho họ (toolBeingUpgraded). " +
                "Có thể là menu cheat nâng cấp công cụ; cũng có thể là công cụ đã nâng cấp do người chơi khác chuyển qua rương.",
                $"{cur.Name} has a tier {t} {b} ({Tiers[t]}{b}) in the inventory while before it was only tier {before}, and Clint has no such tool being upgraded for them (toolBeingUpgraded). " +
                "Possibly a tool upgrade cheat menu; it could also be a tool upgraded by another player and passed through a chest."), fineable: true));
        }
        return found;
    }
}

/// <summary>
/// Nghề không khớp cấp kỹ năng: nghề cấp 5 cần kỹ năng từ 5, nghề cấp 10 cần từ 10 và nghề cấp 5 gốc của nó; mỗi kỹ năng tối đa hai nghề (một mỗi cấp).
/// Mã nghề: kỹ năng = mã chia 6 (0 trồng trọt, 1 câu cá, 2 hái lượm, 3 khai thác, 4 chiến đấu); dư 0 hoặc 1 là cấp 5, dư 2 và 3 thuộc nhánh dư 0, dư 4 và 5 thuộc nhánh dư 1.
/// Cần vi phạm kéo dài vài lần chụp liên tiếp (cấp và nghề là hai trường đồng bộ riêng).
/// </summary>
internal sealed class ProfessionTracker
{
    private readonly GuardOptions _o;
    private readonly Dictionary<string, int> _streak = new();
    private readonly HashSet<string> _reported = new();

    public ProfessionTracker(GuardOptions o) => _o = o;

    private static string[] SkillNames => Loc.English ? new[] { "farming", "fishing", "foraging", "mining", "combat" } : new[] { "trồng trọt", "câu cá", "hái lượm", "khai thác", "chiến đấu" };

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (!cur.HasProfessionInfo || cur.SkillLevels.Count < 5) { _streak.Clear(); return found; }
        var set = new HashSet<int>(cur.Professions);
        var violations = new Dictionary<string, string>();
        for (int skill = 0; skill < 5; skill++)
        {
            var mine = set.Where(p => p >= skill * 6 && p < skill * 6 + 6).ToList();
            int b = skill * 6, level = cur.SkillLevels[skill];
            foreach (int p in mine)
            {
                int r = p - b;
                if (r < 2 && level < 5) violations[$"p{p}"] = Loc.T($"nghề {Name(p)} ({SkillNames[skill]}) cần kỹ năng từ 5 nhưng mới {level}", $"profession {Name(p)} ({SkillNames[skill]}) needs the skill at 5 or more but it is {level}");
                else if (r >= 2 && level < 10) violations[$"p{p}"] = Loc.T($"nghề {Name(p)} ({SkillNames[skill]}) cần kỹ năng 10 nhưng mới {level}", $"profession {Name(p)} ({SkillNames[skill]}) needs the skill at 10 but it is {level}");
                else if (r >= 2 && !set.Contains(b + (r - 2) / 2)) violations[$"p{p}"] = Loc.T($"nghề {Name(p)} ({SkillNames[skill]}) thiếu nghề cấp 5 gốc của nó", $"profession {Name(p)} ({SkillNames[skill]}) is missing its level 5 base profession");
            }
            if (mine.Count(p => p - b < 2) > 1 || mine.Count(p => p - b >= 2) > 1)
                violations[$"s{skill}"] = Loc.T($"kỹ năng {SkillNames[skill]} có {mine.Count} nghề, mỗi cấp chỉ được chọn một", $"skill {SkillNames[skill]} has {mine.Count} professions, only one can be chosen per level");
        }
        foreach (var key in _streak.Keys.Where(k => !violations.ContainsKey(k)).ToList()) _streak.Remove(key);
        foreach (var (key, why) in violations)
        {
            int n = _streak[key] = _streak.GetValueOrDefault(key) + 1;
            if (n < 6 || !_reported.Add(key)) continue;
            found.Add(FindingFactory.Make("nghe-sai", cur, _o.ProfessionPoints,
                Loc.T($"{cur.Name}: nghề không khớp kỹ năng", $"{cur.Name}: profession doesn't match skill"),
                Loc.T($"{cur.Name}: {why}. Nghề chỉ chọn được khi lên cấp 5 và 10. Có thể là menu cheat đổi nghề hay đặt cấp; cũng có thể do mod nghề thêm.",
                $"{cur.Name}: {why}. Professions can only be chosen at levels 5 and 10. Possibly a cheat menu changing professions or levels; it could also be a mod that adds professions."), fineable: true));
        }
        return found;
    }

    private static string Name(int id) => id.ToString();
}

/// <summary>
/// Tự tưới nước: đất chỉ được tưới giữa ngày bằng bình tưới (mưa, vòi phun và vợ chồng tưới giúp đều chạy lúc qua ngày). Nhiều ô đất đổi sang đã tưới giữa hai lần chụp
/// mà không ai ở đó dùng bình tưới là bất thường; có bình thì tối đa vài chục ô mỗi lần. Quy lỗi như luật cây: người đứng một mình ở đó mới bị cộng điểm.
/// </summary>
internal sealed class WaterMonitor
{
    private readonly GuardOptions _o;
    private Dictionary<string, int> _prev = new();
    private int _day = -1;
    private readonly Dictionary<string, long> _canTick = new();

    public WaterMonitor(GuardOptions o) => _o = o;

    public void NewDay() { _prev = new(); _day = -1; }

    /// <summary>Ghi nhận có người đang cầm bình tưới ở một địa điểm.</summary>
    public void NoteCanUse(string location, long tick) => _canTick[location] = tick;

    public readonly record struct Hit(string Location, int Tiles, bool CanNearby, IReadOnlyList<long> Blame);

    public List<Hit> Update(WorldSample world, int gameDay, long tick)
    {
        var hits = new List<Hit>();
        bool sameDay = gameDay == _day;
        var now = new Dictionary<string, int>(world.WateredTiles);
        if (sameDay)
        {
            foreach (var (loc, count) in now)
            {
                if (!_prev.TryGetValue(loc, out var before)) continue;
                int delta = count - before;
                if (delta <= 0) continue;
                bool can = _canTick.TryGetValue(loc, out var t) && tick - t <= 8 * 60;
                bool bad = can ? delta > _o.AutoWaterMaxWithCan : delta >= _o.AutoWaterMinTiles;
                if (!bad) continue;
                var presence = world.CropPresence.TryGetValue(loc, out var pr) ? pr : null;
                var blame = presence is { OtherPresent: false, Observed.Count: 1 } ? presence.Observed.ToList() : new List<long>();
                hits.Add(new Hit(loc, delta, can, blame));
            }
        }
        _prev = now;
        _day = gameDay;
        return hits;
    }
}

/// <summary>
/// Chất lượng Iridium bất thường: số món Iridium trong túi tăng nhanh (từ <see cref="GuardOptions.IridiumBurst"/>) trong một lần chụp và gần đó luật tạo đồ báo đồ không
/// rõ nguồn cho người này thì cộng thêm điểm. Một mình số Iridium tăng chưa đủ (thu hoạch, lấy từ rương đều hợp lệ), nhưng cộng với đồ không ghép được nguồn thì khá chắc.
/// </summary>
internal sealed class IridiumTracker
{
    private readonly GuardOptions _o;
    private int? _prev;
    private long _burstTick = -1;
    private int _burstSize;

    public IridiumTracker(GuardOptions o) => _o = o;

    /// <param name="itemFindingThisRound">Luật tạo đồ vừa báo đồ không rõ nguồn cho người này trong vòng quan sát này.</param>
    public List<Finding> Observe(PlayerSample cur, bool itemFindingThisRound)
    {
        var found = new List<Finding>();
        if (_prev is { } prev && cur.IridiumCount - prev >= _o.IridiumBurst) { _burstTick = cur.Tick; _burstSize = cur.IridiumCount - prev; }
        _prev = cur.IridiumCount;
        if (_burstTick >= 0 && cur.Tick - _burstTick > 30 * 60) _burstTick = -1;
        if (_burstTick >= 0 && itemFindingThisRound)
        {
            _burstTick = -1;
            found.Add(FindingFactory.Make("iridium", cur, _o.IridiumPoints,
                Loc.T($"{cur.Name}: {_burstSize} món chất lượng Iridium không rõ nguồn", $"{cur.Name}: {_burstSize} Iridium-quality items with no known source"),
                Loc.T($"Số món chất lượng Iridium trong túi của {cur.Name} tăng {_burstSize} món trong một lần chụp và luật tạo đồ báo đồ không ghép được nguồn. Có thể là menu cheat thêm đồ chất lượng cao.",
                $"The number of Iridium-quality items in {cur.Name}'s inventory rose by {_burstSize} in one sample and the item rule flagged items with no known source. Possibly a cheat menu adding high-quality items."), fineable: true));
        }
        return found;
    }
}
