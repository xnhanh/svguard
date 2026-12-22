using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Công cụ cho menu cài đặt trong game: đặt lại về mặc định tại chỗ và chuẩn hóa giá trị người dùng nhập.</summary>
public static class GuardOptionsExtensions
{
    /// <summary>
    /// Chép mọi tùy chọn từ <paramref name="source"/> vào <paramref name="target"/> mà giữ nguyên đối tượng đích
    /// (engine, sổ cái và bộ chấm điểm đang giữ tham chiếu tới nó, nên đặt lại phải sửa tại chỗ, không thay đối tượng).
    /// </summary>
    public static void CopyFrom(this GuardOptions target, GuardOptions source)
    {
        foreach (var p in typeof(GuardOptions).GetProperties().Where(p => p.CanRead && p.CanWrite))
        {
            object? v = p.GetValue(source);
            // Danh sách và từ điển: chép bản mới để đối tượng đích không dùng chung với nguồn.
            if (v is List<string> list) v = new List<string>(list);
            else if (v is Dictionary<string, double> dict) v = new Dictionary<string, double>(dict);
            else if (v is Dictionary<string, int> idict) v = new Dictionary<string, int>(idict);
            else if (v is Dictionary<string, List<string>> ldict) v = ldict.ToDictionary(kv => kv.Key, kv => new List<string>(kv.Value), StringComparer.OrdinalIgnoreCase);
            p.SetValue(target, v);
        }
    }

    /// <summary>
    /// Sửa các giá trị vô lý có thể do nhập tay trong config.json hoặc menu: số âm, ngưỡng điểm không tăng dần,
    /// khoảng chụp bằng 0. Trả về true nếu có giá trị bị sửa.
    /// </summary>
    public static bool Normalize(this GuardOptions o)
    {
        bool changed = false;
        void Min(ref int v, int min) { if (v < min) { v = min; changed = true; } }
        void MinD(ref double v, double min) { if (v < min) { v = min; changed = true; } }

        int grace = o.GraceTicks, ttl = o.CreditTtlTicks, qg = o.QiGemGraceTicks, qttl = o.QiGemCreditTtlTicks;
        int geodeTtl = o.GeodeCreditTtlTicks, units = o.GeodeUnitsPerGeode, burst = o.CommonBurstCount;
        Min(ref grace, 1); Min(ref ttl, 1); Min(ref qg, 1); Min(ref qttl, 1); Min(ref geodeTtl, 1); Min(ref units, 1); Min(ref burst, 0);
        o.GraceTicks = grace; o.CreditTtlTicks = ttl; o.QiGemGraceTicks = qg; o.QiGemCreditTtlTicks = qttl;
        o.GeodeCreditTtlTicks = geodeTtl; o.GeodeUnitsPerGeode = units; o.CommonBurstCount = burst;

        double cap = o.GatherAllowanceCapacity, rate = o.GatherAllowancePerSecond, qcap = o.QiGemLootAllowanceCapacity,
               qrate = o.QiGemLootAllowancePerSecond, ppg = o.QiGemPointsPerGem, half = o.HalfLifeSeconds,
               gold = o.MoneyGoldPerPoint, igold = o.ItemGoldPerPoint, minVal = o.MineralFullWeightMinUnitValue, geodeVal = o.GeodeValuePerGeode;
        MinD(ref cap, 0); MinD(ref rate, 0); MinD(ref qcap, 0); MinD(ref qrate, 0); MinD(ref ppg, 0); MinD(ref half, 1);
        MinD(ref gold, 1); MinD(ref igold, 1); MinD(ref minVal, 0); MinD(ref geodeVal, 0);
        o.GatherAllowanceCapacity = cap; o.GatherAllowancePerSecond = rate; o.QiGemLootAllowanceCapacity = qcap;
        o.QiGemLootAllowancePerSecond = qrate; o.QiGemPointsPerGem = ppg; o.HalfLifeSeconds = half;
        o.MoneyGoldPerPoint = gold; o.ItemGoldPerPoint = igold; o.MineralFullWeightMinUnitValue = minVal; o.GeodeValuePerGeode = geodeVal;

        // Ngưỡng mức phải tăng dần: Thấp ≤ Trung bình ≤ Cao ≤ Rất cao.
        double low = Math.Max(0, o.LowThreshold);
        double med = Math.Max(low, o.MediumThreshold);
        double high = Math.Max(med, o.HighThreshold);
        double veryHigh = Math.Max(high, o.VeryHighThreshold);
        if (low != o.LowThreshold || med != o.MediumThreshold || high != o.HighThreshold || veryHigh != o.VeryHighThreshold) changed = true;
        o.LowThreshold = low; o.MediumThreshold = med; o.HighThreshold = high; o.VeryHighThreshold = veryHigh;
        if (o.DayScoreFactor < 1) { o.DayScoreFactor = 1; changed = true; }

        o.QiGemLootAllowanceLocationPrefixes ??= new List<string>();
        o.ItemWeightOverrides ??= new Dictionary<string, double>();
        o.WalnutKeyWeights ??= new Dictionary<string, int>();
        o.RevertKinds ??= new List<string>();
        o.AllowedMods ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (o.RevertPoolWindowSeconds < 1) { o.RevertPoolWindowSeconds = 1; changed = true; }
        int pct = Math.Clamp(o.RevertDebtPercentOfGain, 0, 100);
        if (pct != o.RevertDebtPercentOfGain) { o.RevertDebtPercentOfGain = pct; changed = true; }
        foreach (var (get, set) in new (Func<int>, Action<int>)[] { (() => o.FineGoldMovement, v => o.FineGoldMovement = v), (() => o.FineGoldCrop, v => o.FineGoldCrop = v), (() => o.FineGoldEnergy, v => o.FineGoldEnergy = v), (() => o.FineGoldFriendship, v => o.FineGoldFriendship = v), (() => o.FineGoldWater, v => o.FineGoldWater = v), (() => o.FineGoldTool, v => o.FineGoldTool = v), (() => o.FineGoldProfession, v => o.FineGoldProfession = v), (() => o.FineGoldIridium, v => o.FineGoldIridium = v), (() => o.FineGoldMachine, v => o.FineGoldMachine = v), (() => o.FineGoldBackpack, v => o.FineGoldBackpack = v), (() => o.FineGoldAnimal, v => o.FineGoldAnimal = v), (() => o.FineGoldBuild, v => o.FineGoldBuild = v), (() => o.FineGoldHouse, v => o.FineGoldHouse = v), (() => o.FineGoldAll, v => o.FineGoldAll = v) })
            if (get() < 0) { set(0); changed = true; }
        if (o.MovementFineMaxPerDay < 0) { o.MovementFineMaxPerDay = 0; changed = true; }
        if (o.MovementFineCooldownSeconds < 0) { o.MovementFineCooldownSeconds = 0; changed = true; }
        if (o.BuffSpeedMax < 0) { o.BuffSpeedMax = 0; changed = true; }
        if (o.EnergyStreak < 2) { o.EnergyStreak = 2; changed = true; }
        if (o.LostCropFineGold < 0) { o.LostCropFineGold = 0; changed = true; }
        int msp = Math.Clamp(o.MachineSlowPercent, 0, 300), csp = Math.Clamp(o.CropSkipChancePercent, 0, 100), app = Math.Clamp(o.AnimalPenaltyPoints, 0, 255), pdays = Math.Max(0, o.PenaltyDays);
        if (msp != o.MachineSlowPercent || csp != o.CropSkipChancePercent || app != o.AnimalPenaltyPoints || pdays != o.PenaltyDays)
        {
            o.MachineSlowPercent = msp; o.CropSkipChancePercent = csp; o.AnimalPenaltyPoints = app; o.PenaltyDays = pdays; changed = true;
        }
        if (o.AutoWaterMinTiles < 1) { o.AutoWaterMinTiles = 1; changed = true; }
        if (o.AutoWaterMaxWithCan < o.AutoWaterMinTiles) { o.AutoWaterMaxWithCan = o.AutoWaterMinTiles; changed = true; }
        if (o.IridiumBurst < 1) { o.IridiumBurst = 1; changed = true; }
        if (o.FriendshipJumpMax < 0) { o.FriendshipJumpMax = 0; changed = true; }
        if (o.FriendshipDayMax < 0) { o.FriendshipDayMax = 0; changed = true; }
        if (o.FriendshipManyNpcMin < 0) { o.FriendshipManyNpcMin = 0; changed = true; }
        if (o.FriendshipManyNpcCount < 2) { o.FriendshipManyNpcCount = 2; changed = true; }
        if (o.BuffSpeedRepeatSeconds < 0) { o.BuffSpeedRepeatSeconds = 0; changed = true; }
        int keepM = Math.Max(0, o.RevertDebtKeepMoney), pen = Math.Clamp(o.RevertDebtPenaltyPercent, 0, 100), intr = Math.Clamp(o.RevertDebtDailyInterestPercent, 0, 100);
        int maxX = Math.Clamp(o.RevertDebtMaxExtraPercent, 0, 500), dayMin = Math.Clamp(o.RevertDebtDayEndMinPercent, 0, 100);
        if (keepM != o.RevertDebtKeepMoney || pen != o.RevertDebtPenaltyPercent || intr != o.RevertDebtDailyInterestPercent || maxX != o.RevertDebtMaxExtraPercent || dayMin != o.RevertDebtDayEndMinPercent)
        {
            o.RevertDebtKeepMoney = keepM; o.RevertDebtPenaltyPercent = pen; o.RevertDebtDailyInterestPercent = intr; o.RevertDebtMaxExtraPercent = maxX; o.RevertDebtDayEndMinPercent = dayMin; changed = true;
        }
        int dmin = Math.Max(0, o.RevertDelayMinSeconds), dmax = Math.Max(dmin, o.RevertDelayMaxSeconds), rcap = Math.Max(1, o.RevertMaxPerFarmerPerDay), rwin = Math.Max(1, o.RevertIneffectiveWindowSeconds);
        double rpts = Math.Max(0, o.RevertMinPoints);
        if (dmin != o.RevertDelayMinSeconds || dmax != o.RevertDelayMaxSeconds || rcap != o.RevertMaxPerFarmerPerDay || rwin != o.RevertIneffectiveWindowSeconds || rpts != o.RevertMinPoints) changed = true;
        o.RevertDelayMinSeconds = dmin; o.RevertDelayMaxSeconds = dmax; o.RevertMaxPerFarmerPerDay = rcap; o.RevertIneffectiveWindowSeconds = rwin; o.RevertMinPoints = rpts;
        if (o.RevertMinLevel == ScoreLevel.None) { o.RevertMinLevel = ScoreLevel.Low; changed = true; }
        double skillPts = Math.Max(0, o.SkillPointsPerLevel), xpPer = Math.Max(1, o.SkillXpPerPoint), maxSpeed = Math.Max(1, o.MaxSpeedPxPerTick),
               maxMounted = Math.Max(maxSpeed, o.MaxMountedSpeedPxPerTick), tele = Math.Max(maxMounted, o.TeleportPxPerTick),
               teleTiles = Math.Max(1, o.TeleportMinTiles), spPts = Math.Max(0, o.SpeedPoints), tpPts = Math.Max(0, o.TeleportPoints), wallPts = Math.Max(0, o.WallPoints);
        int xpLimit = Math.Max(1, o.SkillXpJumpLimit), skGrace = Math.Max(1, o.SkillGraceTicks), spStreak = Math.Max(1, o.SpeedStreak), wStreak = Math.Max(1, o.WallStreak);
        if (skillPts != o.SkillPointsPerLevel || xpPer != o.SkillXpPerPoint || maxSpeed != o.MaxSpeedPxPerTick || maxMounted != o.MaxMountedSpeedPxPerTick
            || tele != o.TeleportPxPerTick || teleTiles != o.TeleportMinTiles || spPts != o.SpeedPoints || tpPts != o.TeleportPoints || wallPts != o.WallPoints
            || xpLimit != o.SkillXpJumpLimit || skGrace != o.SkillGraceTicks || spStreak != o.SpeedStreak || wStreak != o.WallStreak) changed = true;
        o.SkillPointsPerLevel = skillPts; o.SkillXpPerPoint = xpPer; o.MaxSpeedPxPerTick = maxSpeed; o.MaxMountedSpeedPxPerTick = maxMounted; o.TeleportPxPerTick = tele;
        o.TeleportMinTiles = teleTiles; o.SpeedPoints = spPts; o.TeleportPoints = tpPts; o.WallPoints = wallPts;
        o.SkillXpJumpLimit = xpLimit; o.SkillGraceTicks = skGrace; o.SpeedStreak = spStreak; o.WallStreak = wStreak;
        int maxFound = Math.Max(130, o.WalnutMaxFound), keyless = Math.Max(0, o.WalnutKeylessAllowance), slack = Math.Max(0, o.WalnutSlack), wg = Math.Max(1, o.WalnutGraceTicks);
        if (maxFound != o.WalnutMaxFound || keyless != o.WalnutKeylessAllowance || slack != o.WalnutSlack || wg != o.WalnutGraceTicks) changed = true;
        o.WalnutMaxFound = maxFound; o.WalnutKeylessAllowance = keyless; o.WalnutSlack = slack; o.WalnutGraceTicks = wg;
        return changed;
    }
}
