using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Hình phạt tự nhiên lên đồ của người cheat (đều tùy chọn, mặc định tắt): máy chế biến chạy chậm hơn, cây không lớn một số đêm, vật nuôi kém hơn.
/// Chỉ đụng đồ có chủ xác định được: máy qua <c>Object.owner</c> (do game ghi lúc đặt), vật nuôi qua <c>FarmAnimal.ownerID</c>, cây qua dấu
/// <c>modData</c> do mod tự ghi khi thấy người đó trồng (game không lưu người trồng). Người được phạt do engine quyết định
/// (<see cref="GuardEngine.IsPenalized"/>). Tất cả chạy trên máy host, đổi trường mạng của bản đồ host.
/// </summary>
internal sealed class WorldPenalties
{
    private const string PlanterKey = "Nhanh.StardewValleyGuard/planter";

    private readonly Func<GuardOptions> _options;
    private readonly Func<GuardEngine> _engineFn;
    private readonly Action<string> _log;
    private readonly Action<long, string, string, string> _note;
    private readonly Random _rng = new();
    private readonly MachineSlowdown _machines = new();
    private readonly Dictionary<(string loc, int x, int y), (int phase, int day, string seed, long owner)> _cropSnapshots = new();

    private GuardEngine _engine => _engineFn();

    public WorldPenalties(Func<GuardOptions> options, Func<GuardEngine> engine, Action<string> log, Action<long, string, string, string> note)
    {
        _options = options;
        _engineFn = engine;
        _log = log;
        _note = note;
    }

    private static int Today => (int)Game1.stats.DaysPlayed;

    private static IEnumerable<GameLocation> AllLocations()
    {
        var list = new List<GameLocation>();
        Utility.ForEachLocation(l => { list.Add(l); return true; }, includeInteriors: true);
        return list;
    }

    // ---------------- Ghi người trồng ----------------

    /// <summary>
    /// Ghi người trồng lên cây mới trồng (modData đồng bộ và lưu theo cây): cây mới ở giai đoạn đầu trong vòng 4 ô quanh một người chơi được theo dõi và không có
    /// người nào khác (kể cả host) gần hơn thì tính là của người đó. Chỉ chạy khi bật phạt cây.
    /// </summary>
    public void TagPlanters(IEnumerable<Farmer> observed, IEnumerable<Farmer> everyone)
    {
        if (!_options().PenaltySlowCrops) return;
        var all = everyone.ToList();
        foreach (var farmer in observed)
        {
            var loc = farmer.currentLocation;
            if (loc == null) continue;
            var center = farmer.Tile;
            for (int dx = -4; dx <= 4; dx++)
            for (int dy = -4; dy <= 4; dy++)
            {
                var tile = new Vector2(center.X + dx, center.Y + dy);
                if (!loc.terrainFeatures.TryGetValue(tile, out var tf) || tf is not HoeDirt dirt) continue;
                var crop = dirt.crop;
                if (crop == null || crop.forageCrop.Value || crop.modData.ContainsKey(PlanterKey)) continue;
                if (crop.currentPhase.Value != 0 || crop.dayOfCurrentPhase.Value != 0) continue;
                bool others = all.Any(o => o.UniqueMultiplayerID != farmer.UniqueMultiplayerID && o.currentLocation == loc
                                           && Vector2.Distance(o.Tile, tile) <= Vector2.Distance(center, tile) + 1);
                if (others) continue;
                crop.modData[PlanterKey] = farmer.UniqueMultiplayerID.ToString();
            }
        }
    }

    private static long PlanterOf(Crop crop) =>
        crop.modData.TryGetValue(PlanterKey, out var s) && long.TryParse(s, out var id) ? id : 0;

    // ---------------- Máy chạy chậm hơn ----------------

    /// <summary>
    /// Quét máy do những người bị phạt đặt: lượt mới của máy (số phút chỉ giảm khi đang chạy, nên tăng nghĩa là bắt đầu lượt mới) bị cộng thêm phần trăm thời gian.
    /// Gọi định kỳ (vài giây một lần), không cần mỗi lần chụp.
    /// </summary>
    public void SlowMachines()
    {
        var o = _options();
        if (!o.PenaltySlowMachines) return;
        var penalized = _engine.PenalizedFarmers(Today);
        if (penalized.Count == 0) return;
        foreach (var loc in AllLocations())
            foreach (var pair in loc.Objects.Pairs)
            {
                var obj = pair.Value;
                if (!obj.bigCraftable.Value || !penalized.Contains(obj.owner.Value)) continue;
                string key = $"{loc.NameOrUniqueName}|{(int)pair.Key.X}|{(int)pair.Key.Y}";
                int minutes = obj.heldObject.Value != null ? obj.MinutesUntilReady : 0;
                int extra = _machines.Observe(key, minutes, o.MachineSlowPercent);
                if (extra <= 0) continue;
                obj.MinutesUntilReady = minutes + extra;
                _log($"PENALTY-MACHINE owner={obj.owner.Value} location={loc.NameOrUniqueName} tile={(int)pair.Key.X},{(int)pair.Key.Y} máy {obj.DisplayName} chạy chậm thêm {extra} phút (+{o.MachineSlowPercent}%)");
                _note(obj.owner.Value, $"Máy {obj.DisplayName} của {Game1.getFarmer(obj.owner.Value)?.Name ?? "người bị phạt"} ở {loc.NameOrUniqueName} chạy chậm thêm {extra} phút (+{o.MachineSlowPercent}%)", UndoKinds.PenaltyMachine,
                    UndoPayload.Encode(("farmer", obj.owner.Value), ("loc", loc.NameOrUniqueName), ("x", (int)pair.Key.X), ("y", (int)pair.Key.Y), ("extra", extra)));
            }
        _machines.EndPass();
    }

    // ---------------- Cuối ngày: vật nuôi kém hơn và ghi cây trước khi qua đêm ----------------

    /// <summary>Trước khi qua đêm: trừ tâm trạng và tình cảm vật nuôi của người bị phạt, và chụp cây của họ để có thể hoàn lại sự lớn qua đêm.</summary>
    public void BeforeNewDay()
    {
        var o = _options();
        _cropSnapshots.Clear();
        var penalized = _engine.PenalizedFarmers(Today);
        if (penalized.Count == 0) return;
        var hurtBy = new Dictionary<long, int>();
        var cropsBy = new Dictionary<long, int>();
        foreach (var loc in AllLocations())
        {
            if (o.PenaltyHurtAnimals)
                foreach (var animal in loc.animals.Values)
                {
                    long owner = animal.ownerID.Value;
                    if (!penalized.Contains(owner)) continue;
                    var (h, f) = WorldPenaltyRules.HurtAnimal(animal.happiness.Value, animal.friendshipTowardFarmer.Value, o.AnimalPenaltyPoints);
                    animal.happiness.Value = h;
                    animal.friendshipTowardFarmer.Value = f;
                    hurtBy[owner] = hurtBy.GetValueOrDefault(owner) + 1;
                }
            if (o.PenaltySlowCrops)
                foreach (var pair in loc.terrainFeatures.Pairs)
                {
                    if (pair.Value is not HoeDirt dirt || dirt.crop is not { } crop || crop.fullyGrown.Value || crop.dead.Value) continue;
                    long owner = PlanterOf(crop);
                    if (!penalized.Contains(owner)) continue;
                    if (!WorldPenaltyRules.CropSkipsGrowth(_rng, o.CropSkipChancePercent)) continue;
                    _cropSnapshots[(loc.NameOrUniqueName, (int)pair.Key.X, (int)pair.Key.Y)] = (crop.currentPhase.Value, crop.dayOfCurrentPhase.Value, crop.indexOfHarvest.Value ?? "", owner);
                    cropsBy[owner] = cropsBy.GetValueOrDefault(owner) + 1;
                }
        }
        foreach (var (owner, n) in hurtBy)
        {
            _log($"PENALTY-ANIMAL owner={owner} {n} vật nuôi bị trừ {o.AnimalPenaltyPoints} tâm trạng và tình cảm");
            string who = Game1.getFarmer(owner)?.Name ?? "người bị phạt";
            _note(owner, $"Vật nuôi của {who} ({n} con) bị giảm {o.AnimalPenaltyPoints} tâm trạng và tình cảm qua đêm", UndoKinds.PenaltyAnimal,
                UndoPayload.Encode(("farmer", owner), ("points", o.AnimalPenaltyPoints)));
        }
        foreach (var (owner, n) in cropsBy)
        {
            _log($"PENALTY-CROP-PLAN owner={owner} {n} cây sẽ không lớn qua đêm");
            string who = Game1.getFarmer(owner)?.Name ?? "người bị phạt";
            _note(owner, $"{n} cây của {who} sẽ không lớn qua đêm", "", "");
        }
    }

    /// <summary>Sau khi qua đêm: đặt lại giai đoạn lớn của các cây đã chọn về trước đêm (như quên tưới).</summary>
    public void AfterNewDay()
    {
        if (_cropSnapshots.Count == 0) return;
        var restoredBy = new Dictionary<long, List<string>>();
        foreach (var ((locName, x, y), snap) in _cropSnapshots)
        {
            var loc = Game1.getLocationFromName(locName);
            if (loc == null || !loc.terrainFeatures.TryGetValue(new Vector2(x, y), out var tf) || tf is not HoeDirt dirt || dirt.crop is not { } crop) continue;
            if (crop.indexOfHarvest.Value != snap.seed || crop.dead.Value) continue;
            if (crop.currentPhase.Value < snap.phase || (crop.currentPhase.Value == snap.phase && crop.dayOfCurrentPhase.Value <= snap.day)) continue;   // không lớn thêm
            // Trạng thái lẽ ra có sau đêm: dùng để hoàn tác (cho cây lớn lại nếu phạt nhầm)
            string undoItem = $"{locName}~{x}~{y}~{snap.seed}~{crop.currentPhase.Value}~{crop.dayOfCurrentPhase.Value}~{snap.phase}~{snap.day}";
            crop.currentPhase.Value = snap.phase;
            crop.dayOfCurrentPhase.Value = snap.day;
            crop.updateDrawMath(new Vector2(x, y));
            if (!restoredBy.TryGetValue(snap.owner, out var list)) restoredBy[snap.owner] = list = new List<string>();
            list.Add(undoItem);
        }
        _cropSnapshots.Clear();
        foreach (var (owner, items) in restoredBy)
        {
            _log($"PENALTY-CROP owner={owner} {items.Count} cây không lớn qua đêm");
            string who = Game1.getFarmer(owner)?.Name ?? "người bị phạt";
            _note(owner, $"{items.Count} cây của {who} đã không lớn qua đêm", UndoKinds.PenaltyCrop,
                UndoPayload.Encode(("farmer", owner), ("items", string.Join(";", items))));
        }
    }
}
