using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.Buffs;
using StardewValley.Objects;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Chụp trạng thái từ game thành các mô hình của Core.
/// Lưu ý: sự kiện InventoryChanged của SMAPI chỉ báo cho người chơi trên máy mình,
/// nên với farmhand phải tự chụp và so hai lần chụp.
/// </summary>
internal static class GameSampler
{
    public static PlayerSample SampleFarmer(Farmer farmer, long tick, bool sourceOnly = false)
    {
        var items = new Dictionary<string, ItemStack>();
        foreach (var item in farmer.Items)
        {
            if (item == null || item.Stack <= 0) continue;
            string id = item.QualifiedItemId;
            long value = Math.Max(0L, (long)item.sellToStorePrice(farmer.UniqueMultiplayerID)) * item.Stack;
            if (items.TryGetValue(id, out var existing))
            {
                items[id] = new ItemStack
                {
                    Id = id, Name = existing.Name, Category = existing.Category, IsGeode = existing.IsGeode,
                    Count = existing.Count + item.Stack, TotalValue = existing.TotalValue + value, IridiumCount = existing.IridiumCount + (item.Quality == 4 ? item.Stack : 0),
                };
            }
            else
            {
                items[id] = new ItemStack { Id = id, Name = item.DisplayName, Category = item.Category, Count = item.Stack, TotalValue = value, IsGeode = IsGeode(item), IridiumCount = item.Quality == 4 ? item.Stack : 0 };
            }
        }

        return new PlayerSample
        {
            FarmerId = farmer.UniqueMultiplayerID,
            Name = farmer.Name,
            Tick = tick,
            GameDay = (int)Game1.stats.DaysPlayed,
            TimeOfDay = Game1.timeOfDay,
            SeparateWallet = Game1.player.team.useSeparateWallets.Value, // cờ của team host, đọc lại mỗi lần chụp
            Money = farmer.Money,
            QiGems = farmer.QiGems, // netQiGems (NetIntDelta): giá trị farmhand gửi lên host dưới dạng chênh lệch
            Location = farmer.currentLocation?.NameOrUniqueName ?? "",
            LocationKind = KindOf(farmer.currentLocation),
            // Cấp thật (không tính buff) và kinh nghiệm: đều là trường Farmer đồng bộ về host
            SkillLevels = new[] { farmer.farmingLevel.Value, farmer.fishingLevel.Value, farmer.foragingLevel.Value, farmer.miningLevel.Value, farmer.combatLevel.Value },
            SkillXp = new[] { farmer.experiencePoints[0], farmer.experiencePoints[1], farmer.experiencePoints[2], farmer.experiencePoints[3], farmer.experiencePoints[4] },
            HasPosition = farmer.currentLocation != null,
            Hidden = SafeHidden(farmer),
            MaxItems = SafeInt(() => farmer.maxItems.Value, -1),
            HouseUpgradeLevel = SafeInt(() => farmer.houseUpgradeLevel.Value, -1),
            DaysUntilHouseUpgrade = SafeInt(() => farmer.daysUntilHouseUpgrade.Value, -1),
            PosX = farmer.Position.X,
            PosY = farmer.Position.Y,
            Mounted = farmer.isRidingHorse(),
            InsideWall = IsInsideWall(farmer),
            TimeMs = Environment.TickCount64,   // đồng hồ thật: game di chuyển theo thời gian thật, không theo tick của host
            HasBuffInfo = TryReadBuffs(farmer, out float buffSpeed, out var unknownBuffs),
            BuffSpeed = buffSpeed,
            UnknownBuffIds = unknownBuffs,
            HasEnergyInfo = TryReadEnergy(farmer, out float stamina, out float maxStamina, out bool usingStaminaTool),
            Stamina = stamina,
            MaxStamina = maxStamina,
            UsingStaminaTool = usingStaminaTool,
            HasFriendshipInfo = TryReadFriendship(farmer, out var friendship),
            Friendship = friendship,
            SourceOnly = sourceOnly,
            EventsSeenCount = SafeEventsSeen(farmer),
            HasToolInfo = TryReadTools(farmer, out var toolIds, out string pendingTool),
            ToolIds = toolIds,
            PendingToolId = pendingTool,
            UsingWateringCan = SafeUsingWateringCan(farmer),
            HasProfessionInfo = TryReadProfessions(farmer, out var professions),
            Professions = professions,
            IridiumCount = items.Values.Sum(s => s.IridiumCount),
            Items = items,
        };
    }

    /// <summary>
    /// Năng lượng: netStamina đồng bộ lên host. Năng lượng tối đa = maxStamina cộng buff (đọc CombinedEffects qua reflection như buff tốc độ, không gọi
    /// farmer.MaxStamina vì nó đi qua buffs.MaxStamina gọi GetValues). Loại các trường hợp công cụ không tốn năng lượng: công cụ Hiệu quả, buff
    /// Tượng Phước Lành, bình tưới không có nước. Máu không đồng bộ nên không đọc.
    /// </summary>
    private static bool TryReadEnergy(Farmer farmer, out float stamina, out float maxStamina, out bool usingStaminaTool)
    {
        stamina = 0; maxStamina = 0; usingStaminaTool = false;
        try
        {
            var effects = CombinedEffectsField?.GetValue(farmer.buffs) as StardewValley.Buffs.BuffEffects;
            if (effects == null) return false;
            stamina = farmer.stamina;
            maxStamina = Math.Max(0, farmer.maxStamina.Value + (int)effects.MaxStamina.Value);
            if (!farmer.UsingTool) return true;
            if (farmer.buffs.AppliedBuffIds.Contains("statue_of_blessings_2")) return true;
            var tool = farmer.CurrentTool;
            if (tool == null || tool.isEfficient.Value) return true;
            usingStaminaTool = tool switch
            {
                StardewValley.Tools.Axe or StardewValley.Tools.Pickaxe or StardewValley.Tools.Hoe => true,
                StardewValley.Tools.WateringCan can => can.WaterLeft > 0,
                _ => false,
            };
            return true;
        }
        catch { return false; }
    }

    /// <summary>Công cụ trong túi đồ và công cụ đang chờ Clint nâng cấp (Farmer.toolBeingUpgraded, đồng bộ). Chỉ đọc.</summary>
    private static bool TryReadTools(Farmer farmer, out IReadOnlyList<string> toolIds, out string pending)
    {
        var ids = new List<string>();
        toolIds = ids;
        pending = "";
        try
        {
            foreach (var item in farmer.Items)
                if (item is StardewValley.Tool) ids.Add(item.QualifiedItemId);
            pending = farmer.toolBeingUpgraded.Value?.QualifiedItemId ?? "";
            return true;
        }
        catch { return false; }
    }

    /// <summary>Số sự kiện cốt truyện đã xem (Farmer.eventsSeen, đồng bộ). -1 nếu không đọc được.</summary>
    private static double? SafeLuck()
    {
        try { return Game1.player.team.sharedDailyLuck.Value; }
        catch { return null; }
    }

    private static int SafeInt(Func<int> read, int fallback)
    {
        try { return read(); }
        catch { return fallback; }
    }

    private static bool SafeHidden(Farmer farmer)
    {
        try { return farmer.hidden.Value; }
        catch { return false; }
    }

    private static int SafeEventsSeen(Farmer farmer)
    {
        try { return farmer.eventsSeen.Count; }
        catch { return -1; }
    }

    private static bool SafeUsingWateringCan(Farmer farmer)
    {
        try { return farmer.UsingTool && farmer.CurrentTool is StardewValley.Tools.WateringCan; }
        catch { return false; }
    }

    /// <summary>Nghề đã chọn (Farmer.professions, đồng bộ). Chỉ đọc.</summary>
    private static bool TryReadProfessions(Farmer farmer, out IReadOnlyList<int> professions)
    {
        var list = new List<int>();
        professions = list;
        try
        {
            foreach (int p in farmer.professions) list.Add(p);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Điểm thân thiết theo NPC (Farmer.friendshipData, đồng bộ). Chỉ đọc.</summary>
    private static bool TryReadFriendship(Farmer farmer, out IReadOnlyDictionary<string, int> friendship)
    {
        var map = new Dictionary<string, int>();
        friendship = map;
        try
        {
            foreach (var pair in farmer.friendshipData.Pairs) map[pair.Key] = pair.Value.Points;
            return true;
        }
        catch { return false; }
    }

    // Mã buff của game ngoài Data/Buffs (Buff.cs dùng ad hoc): thức ăn, đồ uống, cựa Iridium, tượng Calico và Lễ hội Sa mạc.
    private static readonly string[] ExtraKnownBuffIds = { "food", "drink", "iridiumspur", "CalicoStatueSpeed", "DesertFestival" };
    private static HashSet<string>? _knownBuffIds;

    // BuffManager.CombinedEffects là trường protected (đồng bộ). Không dùng buffs.Speed vì hàm đó gọi GetValues, mà GetValues tính lại và xóa trường đồng bộ của người chơi khác khi cờ Dirty đang bật.
    private static readonly System.Reflection.FieldInfo? CombinedEffectsField =
        typeof(StardewValley.Buffs.BuffManager).GetField("CombinedEffects", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

    private static HashSet<string> KnownBuffIds()
    {
        if (_knownBuffIds != null) return _knownBuffIds;
        var set = new HashSet<string>(ExtraKnownBuffIds, StringComparer.OrdinalIgnoreCase);
        try { foreach (var key in DataLoader.Buffs(Game1.content).Keys) set.Add(key); }
        catch { return set; }   // không đọc được dữ liệu buff: giữ danh sách tạm, thử lại lần sau
        return _knownBuffIds = set;
    }

    /// <summary>
    /// Đọc buff đã đồng bộ của người chơi. Chỉ đọc trường đồng bộ (CombinedEffects.Speed qua reflection, AppliedBuffIds), không gọi buffs.Speed vì hàm đó
    /// có thể tính lại và ghi vào các trường của người chơi khác. Lỗi thì coi là không đọc được.
    /// </summary>
    /// <summary>Trường reflection CombinedEffects có tồn tại không (svguard doctor).</summary>
    public static bool BuffReflectionOk => CombinedEffectsField != null;
    public static int KnownBuffCount { get { try { return KnownBuffIds().Count; } catch { return -1; } } }

    private static bool TryReadBuffs(Farmer farmer, out float speed, out IReadOnlyList<string> unknownIds)
    {
        speed = 0;
        unknownIds = Array.Empty<string>();
        try
        {
            var effects = CombinedEffectsField?.GetValue(farmer.buffs) as StardewValley.Buffs.BuffEffects;
            if (effects == null) return false;
            speed = effects.Speed.Value;
            var known = KnownBuffIds();
            var unknown = new List<string>();
            foreach (string id in farmer.buffs.AppliedBuffIds)
                if (!known.Contains(id)) unknown.Add(id);
            unknownIds = unknown;
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// Ô farmhand đang đứng là tường hoặc vật cản của bản đồ (lớp Back/Buildings, GameLocation.isTilePassable) tính ở host.
    /// Không tính đồ vật, nội thất, nhân vật. Đang nằm giường thì bỏ qua. Lỗi đọc bản đồ thì coi là không.
    /// </summary>
    private static bool IsInsideWall(Farmer farmer)
    {
        var loc = farmer.currentLocation;
        if (loc == null || farmer.isInBed.Value) return false;
        try
        {
            var tile = farmer.TilePoint;
            if (!loc.isTileOnMap(tile)) return false;
            return !loc.isTilePassable(new Vector2(tile.X, tile.Y));
        }
        catch { return false; }
    }

    /// <summary>Đọc số Óc chó vàng của đội và dấu vết (khóa thu thập, quả rơi có giới hạn) từ host.</summary>
    public static WalnutSample SampleWalnuts(long tick)
    {
        var state = Game1.netWorldState.Value;
        var team = Game1.player.team;
        var limited = new Dictionary<string, int>();
        foreach (var key in team.limitedNutDrops.Keys)
            limited[key] = team.limitedNutDrops[key];
        return new WalnutSample
        {
            Tick = tick,
            GameDay = (int)Game1.stats.DaysPlayed,
            Found = state.GoldenWalnutsFound,
            Balance = state.GoldenWalnuts,
            ParrotActivated = state.ActivatedGoldenParrot,
            CoconutCracked = state.GoldenCoconutCracked,
            TrackerKeys = team.collectedNutTracker.ToList(),
            BuriedCount = state.FoundBuriedNuts.Count,
            LimitedDrops = limited,
        };
    }

    /// <summary>Geode theo chính game (Utility.IsGeode, gồm Artifact Trove, Golden Coconut và hộp bí ẩn).</summary>
    private static bool IsGeode(Item item)
    {
        try { return Utility.IsGeode(item); }
        catch { return false; }
    }

    /// <summary>Mỏ/Hang Sọ/Hầm núi lửa, ngoài trời, nhà kính hay trong nhà (cờ của chính game).</summary>
    private static LocationKind KindOf(GameLocation? loc)
    {
        if (loc == null) return LocationKind.Unknown;
        if (loc is StardewValley.Locations.MineShaft or StardewValley.Locations.VolcanoDungeon) return LocationKind.Mine;
        if (loc.IsGreenhouse) return LocationKind.Greenhouse;
        return loc.IsOutdoors ? LocationKind.Outdoors : LocationKind.Indoors;
    }

    /// <summary>Chụp rương và đồ rơi ở các địa điểm cho trước.</summary>
    public static WorldSample SampleWorld(IEnumerable<GameLocation> locations)
    {
        var world = new WorldSample { GameDay = (int)Game1.stats.DaysPlayed, TimeOfDay = Game1.timeOfDay, DailyLuck = SafeLuck() };
        var animalIds = new HashSet<long>();
        foreach (var loc in locations)
        {
            string name = loc.NameOrUniqueName;
            if (world.Locations.ContainsKey(name)) continue;
            var li = new LocationItems();

            foreach (var obj in loc.Objects.Values)
            {
                if (obj is Chest chest)
                    AddAll(li.Containers, chest.Items);
                else if (obj is StardewValley.Objects.IndoorPot pot)
                    AddCrop(li, pot.hoeDirt.Value); // chậu cây trong nhà
                // Máy chế biến đã làm xong, chờ người chơi lấy (Object.CheckForActionOnMachine: heldObject → túi, rồi heldObject = null).
                else if (obj.readyForHarvest.Value && obj.heldObject.Value is { Stack: > 0 } output)
                    li.Machines[output.QualifiedItemId] = li.Machines.GetValueOrDefault(output.QualifiedItemId) + output.Stack;
            }

            // Cây trồng chín chờ thu hoạch và quả trên cây ăn quả: cũng là nguồn hợp lệ khi người chơi hái (đồ chuyển vào túi).
            foreach (var feature in loc.terrainFeatures.Values)
            {
                if (feature is StardewValley.TerrainFeatures.HoeDirt dirt) AddCrop(li, dirt);
                else if (feature is StardewValley.TerrainFeatures.FruitTree tree)
                    foreach (var fruit in tree.fruit)
                        if (fruit != null && fruit.Stack > 0)
                            li.Machines[fruit.QualifiedItemId] = li.Machines.GetValueOrDefault(fruit.QualifiedItemId) + fruit.Stack;
            }

            // Công trình có kho riêng (Mill, Junimo Hut...: Building.buildingChests, tên "Input"/"Output") và ao cá (FishPond.output).
            foreach (var building in loc.buildings)
            {
                foreach (var chest in building.buildingChests)
                    AddAll(li.Containers, chest.Items);
                if (building is StardewValley.Buildings.FishPond pond && pond.output.Value is { Stack: > 0 } fish)
                    li.Machines[fish.QualifiedItemId] = li.Machines.GetValueOrDefault(fish.QualifiedItemId) + fish.Stack;
            }

            // Cây đang lớn (để phát hiện cây lớn giữa ngày): chỉ đọc trường cây, không thay đổi gì.
            var cropList = new List<CropState>();
            foreach (var pair in loc.terrainFeatures.Pairs)
                if (pair.Value is StardewValley.TerrainFeatures.HoeDirt hd) AddCropState(cropList, (int)pair.Key.X, (int)pair.Key.Y, hd);
            foreach (var pair in loc.Objects.Pairs)
                if (pair.Value is StardewValley.Objects.IndoorPot pot) AddCropState(cropList, (int)pair.Key.X, (int)pair.Key.Y, pot.hoeDirt.Value);
            if (cropList.Count > 0) world.Crops[name] = cropList;
            int watered = 0;
            foreach (var tf in loc.terrainFeatures.Values)
                if (tf is StardewValley.TerrainFeatures.HoeDirt wd && wd.state.Value == 1) watered++;
            foreach (var o2 in loc.Objects.Values)
                if (o2 is StardewValley.Objects.IndoorPot wp && wp.hoeDirt.Value.state.Value == 1) watered++;
            world.WateredTiles[name] = watered;

            var fridge = loc.GetFridge(false);
            if (fridge != null) AddAll(li.Containers, fridge.Items);

            foreach (var d in loc.debris)
            {
                var item = d.item;
                if (item != null && item.Stack > 0)
                    li.Ground[item.QualifiedItemId] = li.Ground.GetValueOrDefault(item.QualifiedItemId) + item.Stack;
                // Đồ loại "(O)" (Đá quý Qi, Óc chó, quặng, gỗ, đá, cá...) tạo bằng createObjectDebris/createMultipleObjectDebris chỉ có itemId,
                // không có item: mỗi mảnh (chunk) là một món (Debris.collect thêm đúng một món cho mỗi mảnh).
                else if (item == null && !string.IsNullOrEmpty(d.itemId.Value) && d.Chunks.Count > 0)
                {
                    string? id = ItemRegistry.QualifyItemId(d.itemId.Value);
                    if (!string.IsNullOrEmpty(id)) li.Ground[id] = li.Ground.GetValueOrDefault(id) + d.Chunks.Count;
                }
            }

            ScanWatched(world, loc, name, animalIds);
            world.Locations[name] = li;
        }
        return world;
    }

    /// <summary>
    /// Cây trồng đã chín (HoeDirt.readyForHarvest). Mỗi cây tính 2 quả vì ngoài quả chính còn có quả phụ ngẫu nhiên (chất lượng,
    /// nghề nghiệp); quả chỉ được dùng làm nguồn khi cây đó thật sự biến mất khỏi vùng chín, nên không cho phép gì hơn số cây đã thu.
    /// </summary>

    private static void AddCropState(List<CropState> list, int x, int y, StardewValley.TerrainFeatures.HoeDirt? dirt)
    {
        var crop = dirt?.crop;
        if (crop == null || crop.forageCrop.Value) return;
        list.Add(new CropState(x, y, crop.indexOfHarvest.Value ?? "", crop.currentPhase.Value, crop.dayOfCurrentPhase.Value, crop.fullyGrown.Value, crop.dead.Value));
    }
    private static void AddCrop(LocationItems li, StardewValley.TerrainFeatures.HoeDirt? dirt)
    {
        var crop = dirt?.crop;
        if (crop == null || crop.forageCrop.Value || !dirt!.readyForHarvest()) return;
        string? id = ItemRegistry.QualifyItemId(crop.indexOfHarvest.Value);
        if (string.IsNullOrEmpty(id)) return;
        li.Machines[id] = li.Machines.GetValueOrDefault(id) + 2;
    }

    private static void AddAll(Dictionary<string, int> into, IEnumerable<Item?> items)
    {
        foreach (var item in items)
            if (item != null && item.Stack > 0)
                into[item.QualifiedItemId] = into.GetValueOrDefault(item.QualifiedItemId) + item.Stack;
    }

    /// <summary>Giá trị đồ trong thùng giao hàng của người này, cuối ngày sẽ đổi thành tiền.</summary>
    public static double ShippingValue(Farmer farmer)
    {
        double total = 0;
        foreach (var item in Game1.getFarm().getShippingBin(farmer))
            if (item != null && item.Stack > 0)
                total += Math.Max(0, item.sellToStorePrice(farmer.UniqueMultiplayerID)) * (double)item.Stack;
        return total;
    }

    /// <summary>Máy đang chạy, vật nuôi và công trình của địa điểm (chỉ đọc). Dùng cho luật máy chạy nhanh, tình cảm vật nuôi và xây nhanh.</summary>
    private static void ScanWatched(WorldSample world, GameLocation loc, string name, HashSet<long> animalIds)
    {
        try
        {
            foreach (var pair in loc.Objects.Pairs)
            {
                var obj = pair.Value;
                if (obj == null || !obj.bigCraftable.Value || obj.heldObject.Value == null) continue;
                int minutes = obj.MinutesUntilReady;
                if (minutes <= 0 && !obj.readyForHarvest.Value) continue;   // máy đã xong (chờ lấy) vẫn tính, số phút 0: để bắt máy làm xong tức thì
                world.Machines.Add(new MachineState(name, (int)pair.Key.X, (int)pair.Key.Y, obj.DisplayName, obj.heldObject.Value.QualifiedItemId, Math.Max(0, minutes), obj.owner.Value));
            }
        }
        catch { /* không đọc được máy ở địa điểm này: bỏ qua */ }

        try
        {
            foreach (var animal in loc.animals.Values)
                if (animalIds.Add(animal.myID.Value))
                    world.Animals.Add(new AnimalState(animal.myID.Value, name, animal.displayName ?? animal.Name, animal.friendshipTowardFarmer.Value, animal.ownerID.Value));
            foreach (var building in loc.buildings)
            {
                world.Buildings.Add(new BuildingState(name, building.tileX.Value, building.tileY.Value, building.buildingType.Value, building.daysOfConstructionLeft.Value, building.daysUntilUpgrade.Value, building.owner.Value, building.magical.Value));
                var indoors = building.GetIndoors();
                if (indoors == null) continue;
                foreach (var animal in indoors.animals.Values)
                    if (animalIds.Add(animal.myID.Value))
                        world.Animals.Add(new AnimalState(animal.myID.Value, indoors.NameOrUniqueName, animal.displayName ?? animal.Name, animal.friendshipTowardFarmer.Value, animal.ownerID.Value));
            }
        }
        catch { /* không đọc được vật nuôi hay công trình ở địa điểm này: bỏ qua */ }
    }
}
