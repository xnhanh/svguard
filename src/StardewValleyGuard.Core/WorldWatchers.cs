using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Máy chế biến đang chạy (minutesUntilReady &gt; 0). Chủ là Object.owner do game ghi lúc đặt máy.</summary>
public sealed record MachineState(string Location, int X, int Y, string Name, string Output, int Minutes, long Owner);

/// <summary>Vật nuôi trong chuồng và ngoài trời (FarmAnimal). Tình cảm tối đa 1000, chủ là FarmAnimal.ownerID.</summary>
public sealed record AnimalState(long Id, string Location, string Name, int Friendship, long Owner);

/// <summary>Công trình của Robin: số ngày xây còn lại và số ngày nâng cấp còn lại; Magical là công trình do Wizard xây (xong ngay).</summary>
public sealed record BuildingState(string Location, int X, int Y, string Type, int DaysBuild, int DaysUpgrade, long Owner, bool Magical);

/// <summary>Một phát hiện từ thế giới, đã quy cho chủ (người được theo dõi).</summary>
/// <summary>Việc sửa một thứ trong thế giới host: Kind "machine" (Value là số phút chờ dự kiến, Was là số phút cheat đã đặt) hay "animal" (Value là tình cảm trước đó, Was là tình cảm cheat; Id là mã vật nuôi).</summary>
public sealed record WorldFix(string Kind, string Location, int X, int Y, long Id, int Value, int Was);

public sealed record WorldHit(string Rule, long Owner, string Summary, string Explanation, double Points, bool Experimental = false, IReadOnlyList<WorldFix>? Fixes = null);

/// <summary>Cảnh báo cấp đội, không quy được cho ai (vận may đổi giữa ngày).</summary>
public sealed record TeamAlert(string Text);

/// <summary>
/// Ba luật theo dõi thế giới, chỉ so sánh trong cùng một ngày game (qua đêm game tự đổi các số này):
/// máy chế biến chạy nhanh hơn thời gian game, tình cảm vật nuôi nhảy vọt, công trình xây nhanh hơn số ngày của Robin.
/// </summary>
internal sealed class WorldWatchers
{
    private readonly GuardOptions _o;
    private int _day = -1;
    private int _timeMin;
    private double? _luck;

    private sealed class Base { public string Output = ""; public int Minutes; public int TimeMin; public bool Suspect; }
    private readonly Dictionary<(string, int, int), Base> _machines = new();
    private readonly Dictionary<long, int> _animals = new();
    private readonly Dictionary<(string, int, int, string), (int build, int upgrade)> _buildings = new();

    public WorldWatchers(GuardOptions o) => _o = o;

    public static int ToMinutes(int timeOfDay) => timeOfDay / 100 * 60 + timeOfDay % 100;

    public List<WorldHit> Update(WorldSample w, Func<long, bool> observed)
    {
        var hits = new List<WorldHit>();
        int now = ToMinutes(w.TimeOfDay);
        if (_day != w.GameDay || now < _timeMin)
        {
            _day = w.GameDay;
            _machines.Clear(); _animals.Clear(); _buildings.Clear(); _luck = null;   // đổi ngày (hoặc đồng hồ lùi): chỉ lập mốc mới
        }
        _timeMin = now;
        LuckCheck(w, hits);
        if (_o.EnableFastMachineRule) Machines(w, now, observed, hits);
        else _machines.Clear();
        if (_o.EnableAnimalFriendshipRule) Animals(w, observed, hits);
        if (_o.EnableFastBuildRule) Buildings(w, observed, hits);
        return hits;
    }

    private void Machines(WorldSample w, int now, Func<long, bool> observed, List<WorldHit> hits)
    {
        var seen = new HashSet<(string, int, int)>();
        var byOwner = new Dictionary<long, (int count, string where, string what, int drop, int allowed)>();
        var fixesBy = new Dictionary<long, List<WorldFix>>();
        foreach (var m in w.Machines)
        {
            var key = (m.Location, m.X, m.Y);
            seen.Add(key);
            if (!_machines.TryGetValue(key, out var b) || b.Output != m.Output || m.Minutes > b.Minutes)
            {   // máy mới, đổi nguyên liệu hay được nạp lại: mốc mới
                _machines[key] = new Base { Output = m.Output, Minutes = m.Minutes, TimeMin = now };
                continue;
            }
            int drop = b.Minutes - m.Minutes, allowed = now - b.TimeMin + 10 + _o.MachineFastSlackMinutes;
            if (drop <= allowed) { b.Minutes = m.Minutes; b.TimeMin = now; b.Suspect = false; continue; }
            if (!b.Suspect) { b.Suspect = true; continue; }   // nghi ngờ lần đầu: giữ mốc cũ, chờ vòng sau xem giờ game có đuổi kịp không (sự kiện cắt cảnh có thể đẩy giờ)
            int expected = Math.Max(m.Minutes + 1, b.Minutes - (now - b.TimeMin));   // số phút chờ còn lại nếu máy chạy đúng giờ game
            b.Suspect = false; b.Minutes = m.Minutes; b.TimeMin = now;
            if (!observed(m.Owner)) continue;
            if (!fixesBy.TryGetValue(m.Owner, out var fl)) fixesBy[m.Owner] = fl = new List<WorldFix>();
            fl.Add(new WorldFix("machine", m.Location, m.X, m.Y, 0, expected, m.Minutes));
            var cur = byOwner.GetValueOrDefault(m.Owner);
            byOwner[m.Owner] = (cur.count + 1, cur.count == 0 ? m.Location : cur.where, cur.count == 0 ? m.Name : cur.what, Math.Max(cur.drop, drop), cur.count == 0 ? allowed : cur.allowed);
        }
        foreach (var key in _machines.Keys.Where(k => !seen.Contains(k)).ToList()) _machines.Remove(key);
        foreach (var (owner, v) in byOwner)
            hits.Add(new WorldHit("may-nhanh", owner,
                Loc.T($"{v.count} máy chạy nhanh bất thường ở {v.where}", $"{v.count} machines running abnormally fast at {v.where}"),
                Loc.T($"{v.count} máy chế biến của người này (chủ máy ghi lúc đặt) giảm thời gian chờ tới {v.drop} phút trong khi giờ game chỉ trôi khoảng {v.allowed - 10 - _o.MachineFastSlackMinutes} phút (ví dụ {v.what} ở {v.where}). " +
                "Máy chỉ giảm thời gian theo giờ game; làm xong sớm hơn là cheat chạy nhanh máy, hoặc mod đổi tốc độ máy.",
                $"{v.count} processing machines of this player (the owner is recorded when placed) cut their wait time by up to {v.drop} minutes while game time only passed about {v.allowed - 10 - _o.MachineFastSlackMinutes} minutes (for example {v.what} at {v.where}). " +
                "Machines only count down with game time; finishing earlier means a fast-machine cheat, or a mod that changes machine speed."), _o.FastMachinePoints, Experimental: true, Fixes: fixesBy.GetValueOrDefault(owner)));
    }

    private void Animals(WorldSample w, Func<long, bool> observed, List<WorldHit> hits)
    {
        var byOwner = new Dictionary<long, (int count, int jump, string name, string where)>();
        var fixesBy = new Dictionary<long, List<WorldFix>>();
        var seen = new HashSet<long>();
        foreach (var a in w.Animals)
        {
            seen.Add(a.Id);
            if (_animals.TryGetValue(a.Id, out var prev) && a.Friendship - prev >= _o.AnimalFriendshipJump && observed(a.Owner))
            {
                if (!fixesBy.TryGetValue(a.Owner, out var fl)) fixesBy[a.Owner] = fl = new List<WorldFix>();
                fl.Add(new WorldFix("animal", a.Location, 0, 0, a.Id, prev, a.Friendship));
                var c = byOwner.GetValueOrDefault(a.Owner);
                byOwner[a.Owner] = (c.count + 1, Math.Max(c.jump, a.Friendship - prev), c.count == 0 ? a.Name : c.name, c.count == 0 ? a.Location : c.where);
            }
            _animals[a.Id] = a.Friendship;
        }
        foreach (var id in _animals.Keys.Where(k => !seen.Contains(k)).ToList()) _animals.Remove(id);
        foreach (var (owner, v) in byOwner)
            hits.Add(new WorldHit("vat-nuoi", owner,
                Loc.T($"tình cảm vật nuôi tăng vọt: {v.count} con (tối đa +{v.jump})", $"animal friendship spike: {v.count} animals (up to +{v.jump})"),
                Loc.T($"{v.count} vật nuôi của người này tăng tình cảm tới +{v.jump} chỉ trong vài giây (ví dụ {v.name} ở {v.where}). Mỗi lần vuốt ve game cộng 15 (30 nếu có nghề), cho ăn cộng 8 hay 16, mỗi ngày một lần; " +
                "nhảy lên đầy tim ngay là cheat tình cảm vật nuôi.",
                $"{v.count} animals of this player gained up to +{v.jump} friendship within a few seconds (for example {v.name} at {v.where}). Petting gives 15 (30 with the profession), feeding gives 8 or 16, once a day; " +
                "jumping to full hearts at once is an animal friendship cheat."), _o.AnimalFriendshipPoints, Experimental: true, Fixes: fixesBy.GetValueOrDefault(owner)));
    }

    private void Buildings(WorldSample w, Func<long, bool> observed, List<WorldHit> hits)
    {
        var seen = new HashSet<(string, int, int, string)>();
        var byOwner = new Dictionary<long, (int count, string type, string where, int fromBuild)>();
        foreach (var b in w.Buildings)
        {
            var key = (b.Location, b.X, b.Y, b.Type);
            seen.Add(key);
            if (!b.Magical && _buildings.TryGetValue(key, out var prev)
                && ((prev.build > 0 && b.DaysBuild < prev.build) || (prev.upgrade > 0 && b.DaysUpgrade < prev.upgrade)) && observed(b.Owner))
            {
                var c = byOwner.GetValueOrDefault(b.Owner);
                byOwner[b.Owner] = (c.count + 1, c.count == 0 ? b.Type : c.type, c.count == 0 ? b.Location : c.where, Math.Max(c.fromBuild, Math.Max(prev.build, prev.upgrade)));
            }
            _buildings[key] = (b.DaysBuild, b.DaysUpgrade);
        }
        foreach (var k in _buildings.Keys.Where(k => !seen.Contains(k)).ToList()) _buildings.Remove(k);
        foreach (var (owner, v) in byOwner)
            hits.Add(new WorldHit("xay-nhanh", owner,
                Loc.T($"{v.count} công trình xây hay nâng cấp xong sớm (ví dụ {v.type})", $"{v.count} buildings finished building or upgrading early (for example {v.type})"),
                Loc.T($"Số ngày xây hay nâng cấp của {v.count} công trình do người này đặt giảm ngay giữa ngày (từ {v.fromBuild} ngày), ví dụ {v.type} ở {v.where}. " +
                "Robin chỉ trừ ngày lúc qua đêm; công trình của Wizard xong ngay và không bị tính. Giảm giữa ngày là cheat xây nhanh.",
                $"The build or upgrade days of {v.count} buildings placed by this player dropped mid-day (from {v.fromBuild} days), for example {v.type} at {v.where}. " +
                "Robin only counts days down overnight; Wizard buildings finish at once and don't count. A mid-day drop is a fast-construction cheat."), _o.FastBuildPoints));
    }

    private void LuckCheck(WorldSample w, List<WorldHit> hits)
    {
        if (!_o.EnableLuckAlertRule || w.DailyLuck is not double luck) { _luck = null; return; }
        if (_luck is double prev && Math.Abs(luck - prev) > 0.0005 && Math.Abs(Math.Abs(luck) - 0.12) > 0.0005)
            hits.Add(new WorldHit("van-may", 0, Loc.T($"vận may chung đổi giữa ngày từ {prev:0.###} sang {luck:0.###}", $"team luck changed mid-day from {prev:0.###} to {luck:0.###}"),
                Loc.T($"Vận may chung của đội đổi từ {prev:0.###} sang {luck:0.###} giữa ngày. Game chỉ đặt vận may lúc sang ngày, hoặc đúng 0.12 hay -0.12 khi cúng ở tượng. Có thể là menu cheat đổi vận may; không biết ai làm.",
                $"The team's luck changed from {prev:0.###} to {luck:0.###} mid-day. The game only sets luck at the start of a day, or to exactly 0.12 or -0.12 at the statue. Possibly a luck cheat menu; can't tell who."), 0, Experimental: true));
        _luck = luck;
    }
}
