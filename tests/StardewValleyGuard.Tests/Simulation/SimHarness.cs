using System;
using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Tests.Simulation;

/// <summary>Trạng thái giả lập của một farmhand: những gì mod đọc được từ game ở mỗi lần chụp.</summary>
internal sealed class SimFarmer
{
    public long Id;
    public string Name = "";
    public int Money = 500;
    public int QiGems;
    public string Location = "Farm";
    public LocationKind Kind = LocationKind.Outdoors;
    public float X = 1000, Y = 1000;
    public bool Mounted, InsideWall, SeparateWallet = true;
    /// <summary>Buff tốc độ đã đồng bộ (null = host không đọc được buff).</summary>
    public float? BuffSpeed;
    public List<string> UnknownBuffs = new();
    /// <summary>Năng lượng đã đồng bộ (null = host không đọc được).</summary>
    public float? Stamina;
    public float MaxStamina = 270;
    public bool UsingStaminaTool;
    /// <summary>Điểm thân thiết theo NPC (null = host không đọc được).</summary>
    public Dictionary<string, int>? Friendship;
    /// <summary>Công cụ trong túi (null = host không đọc được), công cụ đang chờ Clint, nghề (null = không đọc được), số món Iridium.</summary>
    public List<string>? ToolIds;
    public string PendingTool = "";
    public bool UsingWateringCan;
    public List<int>? Professions;
    public int IridiumCount;
    /// <summary>Số sự kiện cốt truyện đã xem (-1 là host không đọc được).</summary>
    public int EventsSeen = -1;
    public bool Hidden;
    public int MaxItems = 12, HouseLevel = 0, DaysUntilHouse = -1;
    /// <summary>Chỉ học nguồn hợp lệ (host khi chơi ví chung).</summary>
    public bool SourceOnly;
    public int[] Levels = new int[5];
    public int[] Xp = new int[5];
    public readonly Dictionary<string, ItemStack> Items = new();

    public int Count(string id) => Items.TryGetValue(id, out var s) ? s.Count : 0;

    /// <summary>Đặt số lượng một món (giá mỗi món <paramref name="unit"/>). 0 thì xóa khỏi túi.</summary>
    public SimFarmer Set(string id, string name, int count, double unit, int category = -999, bool geode = false)
    {
        if (count <= 0) Items.Remove(id);
        else Items[id] = new ItemStack { Id = id, Name = name, Count = count, TotalValue = (long)(unit * count), Category = category, IsGeode = geode };
        return this;
    }

    public SimFarmer Add(string id, string name, int delta, double unit, int category = -999, bool geode = false) =>
        Set(id, name, Count(id) + delta, unit, category, geode);

    public SimFarmer Remove(string id, int delta)
    {
        if (!Items.TryGetValue(id, out var s)) return this;
        double unit = s.UnitValue;
        return Set(id, s.Name, s.Count - delta, unit, s.Category, s.IsGeode);
    }

    public void Place(string location, LocationKind kind, float x = 1000, float y = 1000)
    {
        Location = location; Kind = kind; X = x; Y = y; InsideWall = false;
    }
}

/// <summary>
/// Giả lập một ván nhiều người cho engine: dựng trạng thái từng farmhand và thế giới, chạy các lần chụp 30 tick một, và
/// ghi lại mọi phát hiện. Dùng để kiểm tra từng kịch bản cheat và chơi bình thường từ đầu tới cuối mà không cần mở game.
/// </summary>
internal sealed class Sim
{
    public const int Step = 30;

    public readonly GuardEngine Engine;
    public readonly Dictionary<long, SimFarmer> Farmers = new();
    public readonly Dictionary<string, LocationItems> World = new();
    public readonly List<Finding> Findings = new();
    public readonly List<WalnutAlert> WalnutAlerts = new();
    public ScoreLevel Escalated;
    /// <summary>Mức cao nhất từng được báo cho mỗi người (điểm giảm dần theo thời gian nên mức hiện tại có thể đã thấp hơn lúc host nhận cảnh báo).</summary>
    public readonly Dictionary<long, ScoreLevel> Peaks = new();
    public long Tick;
    public int Day = 5;

    // Óc chó vàng của đội
    public int WalnutFound, WalnutBalance;
    public readonly List<string> WalnutKeys = new();
    public readonly Dictionary<string, int> WalnutLimited = new();
    public bool ParrotActivated, CoconutCracked;

    /// <summary>Các lần hủy ngầm đã thực hiện (giống lớp mod host): tick, người, phần đã hủy.</summary>
    public readonly List<(long Tick, long FarmerId, RevertAction Applied)> Reverts = new();
    public readonly HashSet<long> RevertIneffective = new();
    /// <summary>Giả lập máy người chơi ghi đè phần vừa hủy ở lần chụp kế tiếp (hủy không có tác dụng).</summary>
    public bool FarmhandOverwrites;
    /// <summary>Có mod đồng hành phía người chơi (chưa làm): chỉ khi đó host mới hủy được đồ, Đá quý, cấp kỹ năng.</summary>
    public bool Companion;
    public readonly List<(long FarmerId, RevertAction Action, string Reason)> Skipped = new();
    public readonly List<(long FarmerId, int Amount)> DebtCreated = new();
    public readonly List<(long FarmerId, int Paid)> DebtPaid = new();
    private readonly List<(long FarmerId, RevertAction A, long Due)> _restore = new();

    public readonly GuardOptions Options;

    public Sim(GuardOptions? options = null)
    {
        Options = options ?? new GuardOptions();
        // Mặc định phát hành tắt các luật chưa thử trong game; mô phỏng bật lại để vẫn kiểm tra logic của chúng.
        Options.EnableBackpackRule = Options.EnableFastBuildRule = Options.EnableHouseUpgradeRule = Options.EnableAutoWaterRule =
            Options.EnableToolUpgradeRule = Options.EnableProfessionRule = Options.EnableIridiumRule = true;
        Engine = new GuardEngine(Options, new Random(1));
    }

    public SimFarmer Join(long id, string name)
    {
        var f = new SimFarmer { Id = id, Name = name };
        Farmers[id] = f;
        Frames(1); // lần chụp đầu làm mốc
        return f;
    }

    /// <summary>Coi trạng thái hiện tại của người này là mốc (như lúc mới vào ván): dùng để đặt túi đồ, tiền ban đầu mà không bị tính là tăng.</summary>
    public void Rebase(SimFarmer f)
    {
        Engine.Forget(f.Id);
        Frames(1);
    }

    public void Leave(SimFarmer f)
    {
        Farmers.Remove(f.Id);
        Engine.Forget(f.Id);
    }

    public LocationItems Loc(string name)
    {
        if (!World.TryGetValue(name, out var li)) World[name] = li = new LocationItems();
        return li;
    }

    // ---------------- Thời gian ----------------

    public void Frames(int n)
    {
        for (int i = 0; i < n; i++) OneFrame(null);
    }

    public void Seconds(double s) => Frames((int)Math.Ceiling(s * 60 / Step));

    /// <summary>Chạy <paramref name="seconds"/> giây trong khi mọi người dùng <paramref name="perFrame"/> để cập nhật (ví dụ đi bộ).</summary>
    public void Run(double seconds, Action<SimFarmer> perFrame)
    {
        int n = (int)Math.Ceiling(seconds * 60 / Step);
        for (int i = 0; i < n; i++) OneFrame(perFrame);
    }

    /// <summary>Đi thẳng theo trục X với tốc độ pixel mỗi tick.</summary>
    public void Walk(SimFarmer f, double pxPerTick, double seconds) =>
        Run(seconds, x => { if (x == f) x.X += (float)(pxPerTick * Step); });

    /// <summary>Chờ đủ lâu cho mọi khoản chờ nguồn quá hạn và được tính điểm.</summary>
    public void Settle() => Seconds(15);

    private void OneFrame(Action<SimFarmer>? perFrame)
    {
        Tick += Step;
        foreach (var (id, a, due) in _restore.Where(r => r.Due <= Tick).ToList())
            if (Farmers.TryGetValue(id, out var rf)) Restore(rf, a);
        _restore.RemoveAll(r => r.Due <= Tick);
        if (perFrame != null) foreach (var f in Farmers.Values) perFrame(f);

        var world = new WorldSample { GameDay = Day, TimeOfDay = TimeOfDay };
        world.DailyLuck = DailyLuck; world.Machines.AddRange(Machines); world.Animals.AddRange(Animals); world.Buildings.AddRange(Buildings);
        foreach (var name in Farmers.Values.Select(f => f.Location).Distinct())
        {
            var src = Loc(name);
            var li = new LocationItems();
            foreach (var (k, v) in src.Containers) li.Containers[k] = v;
            foreach (var (k, v) in src.Ground) li.Ground[k] = v;
            foreach (var (k, v) in src.Machines) li.Machines[k] = v;
            world.Locations[name] = li;
            if (Watered.TryGetValue(name, out var wn))
            {
                world.WateredTiles[name] = wn;
                if (!Crops.ContainsKey(name))
                {
                    var wp = new CropPresence { OtherPresent = HostAt.Contains(name) };
                    wp.Observed.AddRange(Farmers.Values.Where(f => f.Location == name).Select(f => f.Id));
                    world.CropPresence[name] = wp;
                }
            }
            if (Crops.TryGetValue(name, out var crops))
            {
                world.Crops[name] = crops.ToList();
                var pres = new CropPresence { OtherPresent = HostAt.Contains(name) };
                pres.Observed.AddRange(Farmers.Values.Where(f => f.Location == name).Select(f => f.Id));
                world.CropPresence[name] = pres;
            }
        }
        Engine.BeginRound(world, Tick);

        foreach (var f in Farmers.Values.ToList())
        {
            var res = Engine.Observe(new PlayerSample
            {
                FarmerId = f.Id, Name = f.Name, Tick = Tick, GameDay = Day, TimeOfDay = TimeOfDay,
                SeparateWallet = f.SeparateWallet, Money = f.Money, QiGems = f.QiGems,
                Location = f.Location, LocationKind = f.Kind,
                SkillLevels = f.Levels.ToArray(), SkillXp = f.Xp.ToArray(),
                HasPosition = true, Hidden = f.Hidden, MaxItems = f.MaxItems, HouseUpgradeLevel = f.HouseLevel, DaysUntilHouseUpgrade = f.DaysUntilHouse, PosX = f.X, PosY = f.Y, Mounted = f.Mounted, InsideWall = f.InsideWall,
                TimeMs = (long)(Tick * MsPerTick), HasBuffInfo = f.BuffSpeed.HasValue, BuffSpeed = f.BuffSpeed ?? 0, UnknownBuffIds = f.UnknownBuffs.ToArray(),
                HasEnergyInfo = f.Stamina.HasValue, Stamina = f.Stamina ?? 0, MaxStamina = f.MaxStamina, UsingStaminaTool = f.UsingStaminaTool,
                EventsSeenCount = f.EventsSeen, SourceOnly = f.SourceOnly, HasToolInfo = f.ToolIds != null, ToolIds = f.ToolIds?.ToArray() ?? System.Array.Empty<string>(), PendingToolId = f.PendingTool, UsingWateringCan = f.UsingWateringCan,
                HasProfessionInfo = f.Professions != null, Professions = f.Professions?.ToArray() ?? System.Array.Empty<int>(), IridiumCount = f.IridiumCount,
                HasFriendshipInfo = f.Friendship != null, Friendship = f.Friendship != null ? new Dictionary<string, int>(f.Friendship) : new Dictionary<string, int>(),
                Items = f.Items.ToDictionary(kv => kv.Key, kv => kv.Value),
            });
            Findings.AddRange(res.Findings);
            if (res.RevertIneffective) RevertIneffective.Add(f.Id);
            if (res.Escalated is { } e)
            {
                if (e > Escalated) Escalated = e;
                if (!Peaks.TryGetValue(f.Id, out var p) || e > p) Peaks[f.Id] = e;
            }
        }

        Engine.EndRound(Tick);
        RunDueReverts();
        RunWorldFixes();
        RunCropReverts();
        RunDebtPayments();

        if (Farmers.Count > 0)
            WalnutAlerts.AddRange(Engine.ObserveWalnuts(new WalnutSample
            {
                Tick = Tick, GameDay = Day, Found = WalnutFound, Balance = WalnutBalance, ParrotActivated = ParrotActivated,
                CoconutCracked = CoconutCracked, TrackerKeys = WalnutKeys.ToList(), LimitedDrops = new Dictionary<string, int>(WalnutLimited),
            }));
    }


    // ---------------- Hủy ngầm: thực hiện giống lớp mod host ----------------

    /// <summary>Thực hiện việc đặt lại cây như lớp mod host: chỉ đổi cây vẫn đang lớn hơn mốc và cùng loại.</summary>
    public bool WorldOverwrites;
    public readonly List<(long Owner, string Kind, int Count)> WorldFixed = new();
    private readonly List<(WorldFix Fix, long Due)> _reCheat = new();

    /// <summary>Thực hiện việc sửa máy, vật nuôi như lớp mod host; nếu WorldOverwrites thì máy người cheat áp lại số cheat ngay sau đó.</summary>
    private void RunWorldFixes()
    {
        foreach (var (fix, due) in _reCheat.Where(r => r.Due <= Tick).ToList())
        {
            if (fix.Kind == "machine") { int i = Machines.FindIndex(m => m.Location == fix.Location && m.X == fix.X && m.Y == fix.Y); if (i >= 0) Machines[i] = Machines[i] with { Minutes = fix.Was }; }
            else { int i = Animals.FindIndex(a => a.Id == fix.Id); if (i >= 0) Animals[i] = Animals[i] with { Friendship = fix.Was }; }
        }
        _reCheat.RemoveAll(r => r.Due <= Tick);
        foreach (var g in Engine.TakeWorldFixes().GroupBy(p => (p.Owner, p.Fix.Kind)))
        {
            int n = 0;
            foreach (var p in g)
            {
                var f = p.Fix;
                if (f.Kind == "machine") { int i = Machines.FindIndex(m => m.Location == f.Location && m.X == f.X && m.Y == f.Y); if (i < 0) continue; Machines[i] = Machines[i] with { Minutes = f.Value }; }
                else { int i = Animals.FindIndex(a => a.Id == f.Id); if (i < 0) continue; Animals[i] = Animals[i] with { Friendship = f.Value }; }
                n++;
                if (WorldOverwrites) _reCheat.Add((f, Tick + 2 * Step));
            }
            if (n > 0) { Engine.ReportWorldFixed(g.Key.Owner, g.Key.Kind, Tick); WorldFixed.Add((g.Key.Owner, g.Key.Kind, n)); }
        }
    }

    private void RunCropReverts()
    {
        foreach (var plan in Engine.TakeDueCropReverts(Tick, Day))
        {
            var applied = new List<CropRevertItem>();
            var lost = new List<CropRevertItem>();
            bool kill = plan.Kill || Options.CropRevertMode == CropRevertMode.Kill;
            Crops.TryGetValue(plan.Location, out var list);
            foreach (var c in plan.Crops)
            {
                int i = list?.FindIndex(x => x.X == c.X && x.Y == c.Y) ?? -1;
                if (i < 0 || list![i].SeedId != c.SeedId) { lost.Add(c); continue; }       // đã thu hoạch hay đổi loại
                var cur = list[i];
                if (cur.Dead) continue;
                if (!(cur.Phase > c.Phase || (cur.Phase == c.Phase && cur.DayOfPhase > c.DayOfPhase))) continue;
                list[i] = kill ? cur with { Dead = true } : cur with { Phase = c.Phase, DayOfPhase = c.DayOfPhase, FullyGrown = c.FullyGrown };
                applied.Add(c);
                KilledCrops += kill ? 1 : 0;
            }
            Engine.ReportCropReverted(plan, applied, lost, Tick);
            CropReverts.Add((plan.FarmerId, plan.Location, applied.Count));
        }
    }
    public int KilledCrops;

    private void RunDueReverts()
    {
        foreach (var p in Engine.TakeDueReverts(Tick))
        {
            if (!Farmers.TryGetValue(p.FarmerId, out var f)) { Engine.DeferRevert(p, Tick); continue; }   // đang offline: giữ lại, thử sau
            var a = p.Action;
            if (!RevertPolicy.HostCanApply(a, f.SeparateWallet, Companion, out var why)) { Skipped.Add((f.Id, a, why)); continue; }
            RevertAction? applied = null;
            switch (a.Kind)
            {
                case RevertKind.Money:
                    { int t = Math.Min(a.Amount, f.Money); if (t > 0) { f.Money -= t; applied = a with { Amount = t }; } break; }
                case RevertKind.Item:
                    { int t = Math.Min(a.Amount, f.Count(a.ItemId)); if (t > 0) { f.Remove(a.ItemId, t); applied = a with { Amount = t }; } break; }
                case RevertKind.QiGems:
                    { int t = Math.Min(a.Amount, f.QiGems); if (t > 0) { f.QiGems -= t; applied = a with { Amount = t }; } break; }
                case RevertKind.SkillLevel:
                    { int diff = f.Levels[a.Skill] - a.ToLevel; if (diff > 0) { f.Levels[a.Skill] = a.ToLevel; applied = a with { Amount = diff }; } break; }
            }
            int debtAdded = Engine.ReportRevertOutcome(p, applied?.Amount ?? 0, Tick);   // phần chưa lấy lại được thành nợ (chỉ tiền)
            if (debtAdded > 0) DebtCreated.Add((f.Id, debtAdded));
            if (applied == null) continue;
            Reverts.Add((Tick, f.Id, applied));
            if (FarmhandOverwrites) _restore.Add((f.Id, applied, Tick + 2 * Step)); // máy người chơi ghi đè sau khi host đã thấy phần bị hủy
        }
    }


    /// <summary>Thực hiện các khoản trừ nợ như lớp mod host: chỉ ví riêng, không làm tiền âm.</summary>
    private void RunDebtPayments()
    {
        foreach (var pay in Engine.TakeDebtPayments())
        {
            if (!Farmers.TryGetValue(pay.FarmerId, out var f) || !f.SeparateWallet) continue;
            int take = Math.Min(Math.Min(pay.Amount, Engine.GetDebt(pay.FarmerId)), f.Money - pay.Keep);
            if (take <= 0) continue;
            f.Money -= take;
            Engine.ReportDebtPaid(f.Id, take, Tick);
            DebtPaid.Add((f.Id, take));
        }
    }

    /// <summary>Cuối ngày game: lãi và khoản trả tối thiểu cuối ngày, như lớp mod host.</summary>
    public void EndDay()
    {
        foreach (var i in Engine.EndOfDay(Tick)) Interest.Add((i.FarmerId, i.Amount));
        RunDebtPayments();
    }
    public readonly List<(long FarmerId, int Amount)> Interest = new();
    /// <summary>Mili giây thật cho mỗi tick của host (0 = đồng hồ thật không có, tính theo tick). 16,67 là host chạy đủ 60 khung hình mỗi giây, 33,3 là host giật còn 30.</summary>
    public double MsPerTick;
    /// <summary>Cây đang lớn ở từng địa điểm (host đọc từ bản đồ). Test đổi trực tiếp.</summary>
    public readonly Dictionary<string, List<CropState>> Crops = new();
    public int TimeOfDay = 1000;
    public double? DailyLuck;
    public readonly List<MachineState> Machines = new();
    public readonly List<AnimalState> Animals = new();
    public readonly List<BuildingState> Buildings = new();
    /// <summary>Địa điểm có host (người không được theo dõi) đứng.</summary>
    public readonly HashSet<string> HostAt = new();
    /// <summary>Số ô đất đang được tưới ở từng địa điểm.</summary>
    public readonly Dictionary<string, int> Watered = new();
    public readonly List<(long FarmerId, string Location, int Crops)> CropReverts = new();

    private void Restore(SimFarmer f, RevertAction a)
    {
        switch (a.Kind)
        {
            case RevertKind.Money: f.Money += a.Amount; break;
            case RevertKind.QiGems: f.QiGems += a.Amount; break;
            case RevertKind.SkillLevel: f.Levels[a.Skill] += a.Amount; break;
            case RevertKind.Item: f.Add(a.ItemId, a.ItemId, a.Amount, 1000); break;
        }
    }

    // ---------------- Nguồn hợp lệ mà mod host bắt được ----------------

    public void QiClaim(SimFarmer f, int gems) => Engine.NotifyQiGemClaim(f.Id, gems, Tick, "đơn Qi");
    public void OrderMoney(SimFarmer f, int gold) => Engine.NotifyOrderMoney(f.Id, gold, Tick);
    public void TeamGems(int amount) => Engine.NotifyQiGemTeamGrant(Farmers.Keys, amount, Tick);
    public void ShippingBin(SimFarmer f, double value) => Engine.NotifyShippingPayout(f.Id, value);
    public void QuestMoney(SimFarmer f, int gold) => Engine.NotifyQuestMoney(f.Id, gold, Tick);
    public void Mail(SimFarmer f, string mailText) => Engine.NotifyMailReward(f.Id, MailRewards.Parse(mailText), Tick);
    public void FishingTreasure(SimFarmer f) => Engine.NotifyFishingTreasure(f.Id, Tick);
    public void NextDay() { Engine.NotifyDayTransition(); Day++; Engine.NotifyDayStarted(Tick); }

    // ---------------- Kết quả ----------------

    public double Score(SimFarmer f) => Engine.Scorer.GetScore(f.Id, Tick, Day);
    public ScoreLevel Level(SimFarmer f) => Engine.Scorer.GetLevel(f.Id, Tick, Day);
    /// <summary>Mức cao nhất host đã được báo cho người này.</summary>
    public ScoreLevel Peak(SimFarmer f) => Peaks.TryGetValue(f.Id, out var p) ? p : ScoreLevel.None;
    public List<Finding> For(SimFarmer f) => Findings.Where(x => x.FarmerId == f.Id && x.Points > 0).ToList();
    public List<Finding> For(SimFarmer f, string rule) => For(f).Where(x => x.RuleId == rule).ToList();
}
