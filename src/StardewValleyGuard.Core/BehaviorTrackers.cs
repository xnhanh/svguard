using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Đổi điểm kinh nghiệm sang cấp theo đúng bảng của game (Farmer.getBaseExperienceForLevel).</summary>
public static class SkillMath
{
    private static readonly int[] Base = { 100, 380, 770, 1300, 2150, 3300, 4800, 6900, 10000, 15000 };

    /// <summary>Cấp cao nhất mà <paramref name="xp"/> cho phép (0 tới 10).</summary>
    public static int LevelFromXp(int xp)
    {
        int level = 0;
        for (int i = 0; i < Base.Length; i++)
            if (xp >= Base[i]) level = i + 1;
        return level;
    }
}

internal static class FindingFactory
{
    public static Finding Make(string ruleId, PlayerSample s, double points, string summary, string explanation, RevertAction? revert = null, bool fineable = false) => new()
    {
        RuleId = ruleId, FarmerId = s.FarmerId, FarmerName = s.Name, Tick = s.Tick, GameDay = s.GameDay, TimeOfDay = s.TimeOfDay,
        Points = points, Summary = summary, Explanation = explanation, Revert = revert, Fineable = fineable,
    };
}

/// <summary>
/// Kỹ năng: cấp phải do kinh nghiệm quyết định. Menu cheat đặt thẳng cấp thì cấp vượt cấp mà kinh nghiệm cho phép;
/// đặt cả kinh nghiệm thì kinh nghiệm nhảy bất thường giữa hai lần chụp.
/// </summary>
internal sealed class SkillTracker
{
    private static string[] Names => Loc.English ? new[] { "farming", "fishing", "foraging", "mining", "combat" } : new[] { "trồng trọt", "câu cá", "hái lượm", "khai thác", "chiến đấu" };

    private readonly GuardOptions _o;
    private PlayerSample? _prev;
    private readonly int[] _baselineGap = new int[5];
    private readonly long[] _pendingSince = { -1, -1, -1, -1, -1 };

    public SkillTracker(GuardOptions o) => _o = o;

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        int n = Math.Min(5, Math.Min(cur.SkillLevels.Count, cur.SkillXp.Count));
        if (n == 0) return found;
        var prev = _prev;
        _prev = cur;

        for (int i = 0; i < n; i++)
        {
            int gap = Math.Max(0, cur.SkillLevels[i] - SkillMath.LevelFromXp(cur.SkillXp[i]));
            if (prev == null || prev.SkillLevels.Count <= i)
            {
                _baselineGap[i] = gap; // save cũ đã lệch sẵn: lấy làm mốc, không báo
                continue;
            }

            // (1) Cấp vượt cấp mà kinh nghiệm cho phép
            if (gap < _baselineGap[i]) _baselineGap[i] = gap;
            int extra = gap - _baselineGap[i];
            if (extra > 0)
            {
                if (_pendingSince[i] < 0) _pendingSince[i] = cur.Tick;
                else if (cur.Tick - _pendingSince[i] >= _o.SkillGraceTicks)
                {
                    _baselineGap[i] = gap; _pendingSince[i] = -1;
                    double points = extra * _o.SkillPointsPerLevel;
                    int toLevel = cur.SkillLevels[i] - extra;
                    found.Add(FindingFactory.Make("ky-nang", cur, points,
                        Loc.T($"{cur.Name}: kỹ năng {Names[i]} cấp {cur.SkillLevels[i]} nhưng kinh nghiệm chỉ đủ cấp {SkillMath.LevelFromXp(cur.SkillXp[i])}",
                              $"{cur.Name}: {Names[i]} skill is level {cur.SkillLevels[i]} but the experience only reaches level {SkillMath.LevelFromXp(cur.SkillXp[i])}"),
                        Loc.T($"Kỹ năng {Names[i]} của {cur.Name} là cấp {cur.SkillLevels[i]} trong khi {cur.SkillXp[i]} điểm kinh nghiệm chỉ đủ cấp " +
                        $"{SkillMath.LevelFromXp(cur.SkillXp[i])}: cấp tăng thêm {extra} mà kinh nghiệm không tăng theo. Điểm: {extra} × {_o.SkillPointsPerLevel:0.#} = {points:0.0}.",
                        $"{cur.Name}'s {Names[i]} skill is level {cur.SkillLevels[i]} while {cur.SkillXp[i]} experience points only reach level " +
                        $"{SkillMath.LevelFromXp(cur.SkillXp[i])}: {extra} extra levels without matching experience. Points: {extra} × {_o.SkillPointsPerLevel:0.#} = {points:0.0}."), RevertAction.SkillLevel(i, toLevel, extra)));
                }
            }
            else _pendingSince[i] = -1;

            // (2) Kinh nghiệm nhảy bất thường
            int dxp = cur.SkillXp[i] - prev.SkillXp[i];
            if (dxp > _o.SkillXpJumpLimit)
            {
                double points = dxp / _o.SkillXpPerPoint;
                found.Add(FindingFactory.Make("ky-nang", cur, points,
                    Loc.T($"{cur.Name}: kinh nghiệm {Names[i]} tăng {dxp} trong một lần chụp", $"{cur.Name}: {Names[i]} experience rose by {dxp} in one sample"),
                    Loc.T($"Kinh nghiệm kỹ năng {Names[i]} của {cur.Name} tăng {dxp} điểm trong {cur.Tick - prev.Tick} tick, vượt mức {_o.SkillXpJumpLimit} " +
                    $"mà chơi bình thường đạt được. Điểm: {dxp} / {_o.SkillXpPerPoint:0} = {points:0.0}.",
                    $"{cur.Name}'s {Names[i]} experience rose by {dxp} points in {cur.Tick - prev.Tick} ticks, above the {_o.SkillXpJumpLimit} " +
                    $"that normal play reaches. Points: {dxp} / {_o.SkillXpPerPoint:0} = {points:0.0}.")));
            }
        }
        return found;
    }
}

/// <summary>
/// Di chuyển: so hai lần chụp liên tiếp trong cùng một địa điểm. Dịch chuyển (quá nhanh để là đi bộ), chạy quá nhanh
/// kéo dài, và đứng trong tường mà vẫn di chuyển. Đổi địa điểm (cửa, totem, cầu thang) không bao giờ bị tính.
/// </summary>
internal sealed class MovementTracker
{
    private readonly GuardOptions _o;
    private PlayerSample? _prev;
    private int _speedStreak;
    private int _wallStreak;
    private int _buffStreak;
    private long _buffLastTick = -1_000_000_000;
    private long _eventGraceUntil = -1_000_000_000;
    private long _hiddenSince = -1, _hiddenGraceUntil = -1_000_000_000;
    internal const int HiddenGraceSeconds = 5, HiddenMaxMinutes = 10;
    /// <summary>Sau khi người chơi xem xong một sự kiện cốt truyện (eventsSeen tăng), game đặt lại vị trí họ nhiều lần: bỏ qua luật dịch chuyển và tốc độ trong khoảng này.</summary>
    internal const int EventGraceSeconds = 20;
    private readonly HashSet<string> _seenUnknownBuffs = new();

    public MovementTracker(GuardOptions o) => _o = o;

    /// <summary>Khoảng cách giữa hai lần chụp, quy ra tick của game (60 một giây). Dùng đồng hồ thật nếu có, vì game di chuyển theo thời gian thật chứ không theo vòng lặp của host.</summary>
    private static double ElapsedTicks(PlayerSample prev, PlayerSample cur) =>
        prev.TimeMs > 0 && cur.TimeMs > 0 ? (cur.TimeMs - prev.TimeMs) * 0.06 : cur.Tick - prev.Tick;

    public List<Finding> Observe(PlayerSample cur)
    {
        var found = new List<Finding>();
        if (_o.EnableBuffSpeedRule) ObserveBuffs(cur, found);
        if (_prev != null && _prev.EventsSeenCount >= 0 && cur.EventsSeenCount > _prev.EventsSeenCount) _eventGraceUntil = cur.Tick + EventGraceSeconds * 60L;
        if (cur.Hidden)
        {
            if (_hiddenSince < 0) _hiddenSince = cur.Tick;
            if (cur.Tick - _hiddenSince < HiddenMaxMinutes * 3600L) { _hiddenGraceUntil = cur.Tick + HiddenGraceSeconds * 60L; _speedStreak = _wallStreak = 0; _prev = null; return found; }   // cắt cảnh hay chuyển cảnh: không so vị trí (ẩn quá lâu thì không tin, tránh dùng làm lỗ hổng)
        }
        else _hiddenSince = -1;
        if (!cur.HasPosition) { _prev = null; return found; }
        var prev = _prev;
        _prev = cur;
        if (prev == null || !prev.HasPosition || prev.Location != cur.Location || cur.Tick < _eventGraceUntil || cur.Tick < _hiddenGraceUntil)
        {
            _speedStreak = _wallStreak = 0;
            return found;
        }
        double dt = ElapsedTicks(prev, cur);
        if (dt <= 0 || dt > 300) { _speedStreak = _wallStreak = 0; return found; } // chụp lâu mới tới: không so sánh

        double dist = Math.Sqrt(Math.Pow(cur.PosX - prev.PosX, 2) + Math.Pow(cur.PosY - prev.PosY, 2));
        double speed = dist / dt;

        if (speed > _o.TeleportPxPerTick && dist >= _o.TeleportMinTiles * 64)
        {
            _speedStreak = 0;
            found.Add(FindingFactory.Make("di-chuyen", cur, _o.TeleportPoints,
                Loc.T($"{cur.Name}: dịch chuyển khoảng {dist / 64:0} ô trong {dt:0} tick", $"{cur.Name}: teleported about {dist / 64:0} tiles in {dt:0} ticks"),
                Loc.T($"{cur.Name} di chuyển {dist / 64:0.#} ô trong {dt:0} tick ở {cur.Location} ({speed:0} pixel mỗi tick, chạy tối đa khoảng {_o.MaxSpeedPxPerTick:0}). " +
                "Có thể là menu cheat, cũng có thể là cảnh quay (sự kiện) hoặc totem dịch chuyển trong cùng một địa điểm.",
                $"{cur.Name} moved {dist / 64:0.#} tiles in {dt:0} ticks at {cur.Location} ({speed:0} pixels per tick, running tops out around {_o.MaxSpeedPxPerTick:0}). " +
                "Possibly a cheat menu; it could also be a cutscene (event) or a warp totem within the same location."), fineable: true));
        }
        else
        {
            double limit = cur.Mounted || prev.Mounted ? _o.MaxMountedSpeedPxPerTick : _o.MaxSpeedPxPerTick;
            if (speed > limit)
            {
                if (++_speedStreak >= _o.SpeedStreak)
                {
                    _speedStreak = 0;
                    found.Add(FindingFactory.Make("di-chuyen", cur, _o.SpeedPoints,
                        Loc.T($"{cur.Name}: chạy nhanh {speed:0} pixel mỗi tick", $"{cur.Name}: running at {speed:0} pixels per tick"),
                        Loc.T($"{cur.Name} giữ tốc độ khoảng {speed:0} pixel mỗi tick trong {_o.SpeedStreak} lần chụp liên tiếp ở {cur.Location}, " +
                        $"vượt mức {limit:0} của {(cur.Mounted || prev.Mounted ? "cưỡi ngựa" : "chạy bộ")} (đã tính thuốc tăng tốc). Có thể là menu cheat tăng tốc.",
                        $"{cur.Name} kept about {speed:0} pixels per tick for {_o.SpeedStreak} samples in a row at {cur.Location}, " +
                        $"above the {limit:0} limit for {(cur.Mounted || prev.Mounted ? "riding a horse" : "running")} (speed food included). Possibly a speed cheat menu."), fineable: true));
                }
            }
            else _speedStreak = 0;
        }

        // Đứng trong tường mà vẫn di chuyển (đứng yên trong tường, ví dụ kẹt, không bị tính)
        if (cur.InsideWall && prev.InsideWall && dist > 16)
        {
            if (++_wallStreak >= _o.WallStreak)
            {
                _wallStreak = 0;
                found.Add(FindingFactory.Make("di-chuyen", cur, _o.WallPoints,
                    Loc.T($"{cur.Name}: đi xuyên vật cản ở {cur.Location}", $"{cur.Name}: walking through obstacles at {cur.Location}"),
                    Loc.T($"{cur.Name} đứng trên ô là tường hoặc vật cản của bản đồ và vẫn di chuyển trong {_o.WallStreak} lần chụp liên tiếp. " +
                    "Có thể là menu cheat đi xuyên tường; cũng có thể là kẹt hoặc ô đặc biệt của bản đồ.",
                    $"{cur.Name} stands on a wall or obstacle tile of the map and still moved for {_o.WallStreak} samples in a row. " +
                    "Possibly a walk-through-walls cheat menu; it could also be a stuck spot or a special map tile.")));
            }
        }
        else if (!cur.InsideWall) _wallStreak = 0;
        return found;
    }

    /// <summary>
    /// Buff tốc độ: Farmer.buffs được đồng bộ lên host nên đọc thẳng được, không phụ thuộc vị trí hay lag. Tổng buff tốc độ vượt mức hợp lệ
    /// hai lần chụp liên tiếp (tránh nhiễu đồng bộ) thì cộng điểm, nhắc lại sau <see cref="GuardOptions.BuffSpeedRepeatSeconds"/> giây nếu còn.
    /// Mã buff lạ chỉ cộng điểm nhẹ một lần mỗi mã (có thể là mod hợp lệ).
    /// </summary>
    private void ObserveBuffs(PlayerSample cur, List<Finding> found)
    {
        if (!cur.HasBuffInfo) { _buffStreak = 0; return; }
        if (cur.BuffSpeed > _o.BuffSpeedMax)
        {
            if (++_buffStreak >= 2 && cur.Tick - _buffLastTick >= _o.BuffSpeedRepeatSeconds * 60L)
            {
                _buffLastTick = cur.Tick;
                found.Add(FindingFactory.Make("di-chuyen", cur, _o.BuffSpeedPoints,
                    Loc.T($"{cur.Name}: buff tốc độ +{cur.BuffSpeed:0.#}", $"{cur.Name}: speed buff +{cur.BuffSpeed:0.#}"),
                    Loc.T($"{cur.Name} đang có buff tốc độ +{cur.BuffSpeed:0.#}, vượt mức hợp lệ tối đa {_o.BuffSpeedMax:0.#} " +
                    $"(thức ăn, đồ uống và buff sự kiện cộng lại khoảng 4). Buff được đồng bộ nên host đọc trực tiếp. Có thể là menu cheat tăng tốc.",
                    $"{cur.Name} has a speed buff of +{cur.BuffSpeed:0.#}, above the valid maximum of {_o.BuffSpeedMax:0.#} " +
                    $"(food, drinks and event buffs add up to about 4). Buffs are synced, so the host reads them directly. Possibly a speed cheat menu."), fineable: true));
            }
        }
        else _buffStreak = 0;

        foreach (var id in cur.UnknownBuffIds)
        {
            if (_o.BuffUnknownIdPoints <= 0 || !_seenUnknownBuffs.Add(id)) continue;
            found.Add(FindingFactory.Make("di-chuyen", cur, _o.BuffUnknownIdPoints,
                Loc.T($"{cur.Name}: buff lạ \"{id}\"", $"{cur.Name}: unknown buff \"{id}\""),
                Loc.T($"{cur.Name} đang chạy buff có mã \"{id}\" không có trong dữ liệu buff của game. Có thể do mod cheat thêm, cũng có thể là mod hợp lệ nên chỉ cộng điểm nhẹ.",
                $"{cur.Name} is running a buff with id \"{id}\" that is not in the game's buff data. Possibly added by a cheat mod, or a valid mod, so it only adds light points.")));
        }
    }
}
