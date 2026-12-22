using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>Một chồng đồ cùng loại trong túi (đã gộp mọi chất lượng).</summary>
public sealed class ItemStack
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public int Count { get; init; }
    /// <summary>Tổng giá bán của cả chồng, theo giá game tính.</summary>
    public long TotalValue { get; init; }
    public int Category { get; init; }
    /// <summary>Geode (kể cả Artifact Trove, Golden Coconut, hộp bí ẩn): đập ra đồ khoáng sản/đá/quặng ở bất cứ đâu có Clint hay người chơi tự đập.</summary>
    public bool IsGeode { get; init; }
    /// <summary>Số món chất lượng Iridium trong chồng (Item.Quality 4).</summary>
    public int IridiumCount { get; init; }

    public double UnitValue => Count <= 0 ? 0 : (double)TotalValue / Count;
}

/// <summary>Ảnh chụp trạng thái của một farmhand tại một thời điểm.</summary>
public sealed class PlayerSample
{
    public long FarmerId { get; init; }
    public string Name { get; init; } = "";
    public long Tick { get; init; }
    public int GameDay { get; init; }
    public int TimeOfDay { get; init; }
    public bool SeparateWallet { get; init; } = true;
    public int Money { get; init; }
    /// <summary>Đá quý của Qi (Farmer.netQiGems). Luôn tính theo từng người, không phụ thuộc ví riêng hay chung.</summary>
    public int QiGems { get; init; }
    /// <summary>Loại địa điểm farmhand đang đứng. <see cref="LocationKind.Unknown"/> (mặc định) = không biết, coi như kiếm được mọi thứ.</summary>
    public LocationKind LocationKind { get; init; } = LocationKind.Unknown;
    /// <summary>Cấp kỹ năng thật (không tính buff), theo thứ tự game: 0 trồng trọt, 1 câu cá, 2 hái lượm, 3 khai thác, 4 chiến đấu. Rỗng = không biết.</summary>
    public IReadOnlyList<int> SkillLevels { get; init; } = System.Array.Empty<int>();
    /// <summary>Điểm kinh nghiệm của từng kỹ năng, cùng thứ tự với <see cref="SkillLevels"/>.</summary>
    public IReadOnlyList<int> SkillXp { get; init; } = System.Array.Empty<int>();
    /// <summary>Có vị trí trong ảnh chụp không (false thì bỏ qua luật di chuyển).</summary>
    public bool HasPosition { get; init; }
    /// <summary>Vị trí tính bằng pixel trong địa điểm hiện tại (64 pixel một ô).</summary>
    public float PosX { get; init; }
    public float PosY { get; init; }
    /// <summary>Đang cưỡi ngựa (tốc độ tối đa cao hơn).</summary>
    public bool Mounted { get; init; }
    /// <summary>Ô đang đứng là tường hay vật cản của bản đồ (lớp Buildings), tính ở host.</summary>
    public bool InsideWall { get; init; }
    public string Location { get; init; } = "";
    /// <summary>Đồng hồ thật (mili giây) lúc chụp. 0 = không biết, khi đó tốc độ tính theo tick (60 tick một giây). Game di chuyển theo thời gian thật nên đo tốc độ bằng đồng hồ thật để host giật lag không gây báo nhầm.</summary>
    public long TimeMs { get; init; }
    /// <summary>Farmer.hidden (đồng bộ): game đặt true khi người chơi đang trong cắt cảnh không phải lễ hội, đang chuyển cảnh (warp, locationRequest) hoặc lên xe buýt. Luật di chuyển tạm nghỉ khi true.</summary>
    public bool Hidden { get; init; }
    /// <summary>Số ô túi đồ tối đa (Farmer.maxItems, đồng bộ); -1 là không đọc được. Chỉ tăng ở tiệm Pierre: 12 lên 24 giá 2.000g, 24 lên 36 giá 10.000g.</summary>
    public int MaxItems { get; init; } = -1;
    /// <summary>Cấp nhà (Farmer.houseUpgradeLevel, đồng bộ); -1 là không đọc được. Chỉ tăng qua Robin: trả tiền và gỗ, 3 ngày sau lên cấp lúc qua đêm.</summary>
    public int HouseUpgradeLevel { get; init; } = -1;
    /// <summary>Số ngày còn lại tới khi Robin xong việc nâng nhà (Farmer.daysUntilHouseUpgrade, đồng bộ); -1 là không có đơn.</summary>
    public int DaysUntilHouseUpgrade { get; init; } = -1;
    /// <summary>Có đọc được buff đã đồng bộ của người này không (false thì bỏ qua luật buff tốc độ).</summary>
    public bool HasBuffInfo { get; init; }
    /// <summary>Tổng buff tốc độ của người này (Farmer.buffs.Speed, đồng bộ lên host).</summary>
    public float BuffSpeed { get; init; }
    /// <summary>Mã buff đang chạy mà không thuộc danh sách của game (Data/Buffs và vài mã game tự dùng): có thể do mod cheat thêm, cũng có thể do mod hợp lệ.</summary>
    public IReadOnlyList<string> UnknownBuffIds { get; init; } = System.Array.Empty<string>();
    /// <summary>Có đọc được năng lượng của người này không (Farmer.netStamina đồng bộ lên host). Máu (Farmer.health) KHÔNG đồng bộ nên không có.</summary>
    public bool HasEnergyInfo { get; init; }
    /// <summary>Số sự kiện cốt truyện người này đã xem (Farmer.eventsSeen, đồng bộ); -1 là không biết. Tăng lên nghĩa là vừa xem một sự kiện: NPC có thể vừa trao quà hay tiền tận tay.</summary>
    public int EventsSeenCount { get; init; } = -1;
    /// <summary>Chỉ dùng để học nguồn hợp lệ (ví dụ host khi chơi ví chung): không chấm điểm, không phản ứng.</summary>
    public bool SourceOnly { get; init; }
    public float Stamina { get; init; }
    public float MaxStamina { get; init; }
    /// <summary>Đang dùng rìu, cuốc chim, cuốc hay bình tưới có nước (công cụ tốn năng lượng mỗi lần dùng) và không thuộc diện không tốn năng lượng (công cụ Hiệu quả, buff Tượng Phước Lành).</summary>
    public bool UsingStaminaTool { get; init; }
    /// <summary>Có đọc được quan hệ NPC của người này không (Farmer.friendshipData đồng bộ).</summary>
    public bool HasFriendshipInfo { get; init; }
    /// <summary>Điểm thân thiết theo tên NPC (250 điểm một tim).</summary>
    public IReadOnlyDictionary<string, int> Friendship { get; init; } = new Dictionary<string, int>();
    /// <summary>Có đọc được công cụ và việc nâng cấp ở Clint không (toolBeingUpgraded và túi đồ đồng bộ).</summary>
    public bool HasToolInfo { get; init; }
    /// <summary>Mã công cụ nâng cấp được trong túi đồ, ví dụ (T)Axe, (T)CopperAxe, (T)IridiumPickaxe (từ game 1.6 mỗi cấp là một mã riêng).</summary>
    public IReadOnlyList<string> ToolIds { get; init; } = System.Array.Empty<string>();
    /// <summary>Mã công cụ đang chờ Clint nâng cấp (Farmer.toolBeingUpgraded), rỗng nếu không có.</summary>
    public string PendingToolId { get; init; } = "";
    public bool UsingWateringCan { get; init; }
    /// <summary>Có đọc được nghề không (Farmer.professions đồng bộ).</summary>
    public bool HasProfessionInfo { get; init; }
    public IReadOnlyList<int> Professions { get; init; } = System.Array.Empty<int>();
    /// <summary>Số món chất lượng Iridium trong túi đồ (Item.Quality 4).</summary>
    public int IridiumCount { get; init; }
    public IReadOnlyDictionary<string, ItemStack> Items { get; init; } = new Dictionary<string, ItemStack>();
}

/// <summary>Đồ nằm trong rương và đồ rơi dưới đất của một địa điểm (id → số lượng).</summary>
public sealed class LocationItems
{
    public Dictionary<string, int> Containers { get; } = new();
    /// <summary>Đồ đã làm xong nằm trong máy chế biến chờ lấy (readyForHarvest): Crystalarium, Keg, Preserves Jar, Furnace, Tượng May Mắn Bất Tận... (id → số lượng).</summary>
    public Dictionary<string, int> Machines { get; } = new();
    public Dictionary<string, int> Ground { get; } = new();
}

/// <summary>Ảnh chụp thế giới ở những địa điểm đang có farmhand.</summary>
public sealed class WorldSample
{
    public int GameDay { get; set; }
    public Dictionary<string, LocationItems> Locations { get; } = new();
    /// <summary>Cây trồng chưa lớn hẳn ở từng địa điểm (chỉ cây còn đang lớn; cây đã lớn hẳn không cần theo dõi).</summary>
    public Dictionary<string, List<CropState>> Crops { get; } = new();
    /// <summary>Số ô đất cuốc đang được tưới (HoeDirt.state = 1) ở từng địa điểm.</summary>
    public Dictionary<string, int> WateredTiles { get; } = new();
    /// <summary>Ai đang đứng ở mỗi địa điểm có cây: người được theo dõi (farmhand) và có người khác (host) hay không. Dùng để quy lỗi khi cây lớn bất thường.</summary>
    public Dictionary<string, CropPresence> CropPresence { get; } = new();
    /// <summary>Giờ trong ngày của game lúc chụp (Game1.timeOfDay, dạng 1250 là 12:50, có thể quá 2400 tới 2600).</summary>
    public int TimeOfDay { get; set; }
    public List<MachineState> Machines { get; } = new();
    public List<AnimalState> Animals { get; } = new();
    public List<BuildingState> Buildings { get; } = new();
    /// <summary>Vận may chung của đội (team.sharedDailyLuck, đồng bộ); null là không đọc được. Game chỉ đổi lúc sang ngày hay khi cúng ở tượng (đúng 0.12 hay -0.12).</summary>
    public double? DailyLuck { get; set; }
}

public enum ScoreLevel
{
    None = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    VeryHigh = 4
}

/// <summary>Một phát hiện đáng ngờ do một luật trả về, đã kèm điểm và lý do.</summary>
public sealed class Finding
{
    public string RuleId { get; init; } = "";
    public long FarmerId { get; init; }
    public string FarmerName { get; init; } = "";
    public long Tick { get; init; }
    public int GameDay { get; init; }
    public int TimeOfDay { get; init; }
    public double Points { get; init; }
    /// <summary>Một dòng ngắn, hiện trên màn hình host.</summary>
    public string Summary { get; init; } = "";
    /// <summary>Giải thích đầy đủ: sự kiện gì, lúc nào, vì sao không ghép được nguồn.</summary>
    public string Explanation { get; init; } = "";
    /// <summary>Phần gian lận có thể hủy ngầm (nếu bật tùy chọn). Null nếu luật này không hủy được.</summary>
    public RevertAction? Revert { get; init; }
    /// <summary>Có thể bị phạt tiền (tùy chọn <see cref="GuardOptions.EnableMovementFine"/>): dịch chuyển, chạy nhanh, buff tốc độ.</summary>
    public bool Fineable { get; init; }
    /// <summary>Luật thử nghiệm (có thể bắt nhầm): chỉ ghi nhật ký, không cộng điểm, không phạt, trừ khi bật ExperimentalCountsScore.</summary>
    public bool Experimental { get; init; }
}

/// <summary>Loại địa điểm, dùng để biết đồ nào thật sự kiếm được ở đó (xem <see cref="ItemCategories.CanGatherAt"/>).</summary>
public enum LocationKind
{
    Unknown = 0,
    /// <summary>Ngoài trời (GameLocation.IsOutdoors): trang trại, thị trấn, rừng, bãi biển, đảo...</summary>
    Outdoors,
    /// <summary>Mỏ, Hang Sọ (MineShaft) và Hầm núi lửa (VolcanoDungeon).</summary>
    Mine,
    /// <summary>Nhà kính.</summary>
    Greenhouse,
    /// <summary>Trong nhà: nhà chính, nhà cabin, cửa hàng, hầm...</summary>
    Indoors,
}

/// <summary>Một cây trồng đang lớn trên ô đất. Chỉ giai đoạn lớn thay đổi lúc qua ngày; thay đổi giữa ngày là bất thường.</summary>
public sealed record CropState(int X, int Y, string SeedId, int Phase, int DayOfPhase, bool FullyGrown, bool Dead);

/// <summary>Người đang đứng ở một địa điểm có cây.</summary>
public sealed class CropPresence
{
    public List<long> Observed { get; } = new();
    /// <summary>Có người chơi không được theo dõi (host tin cậy) đứng đó: không thể quy lỗi cho farmhand.</summary>
    public bool OtherPresent { get; set; }
}

/// <summary>Cách hủy cây bị cheat cho lớn nhanh.</summary>
public enum CropRevertMode
{
    /// <summary>Đặt lại giai đoạn lớn về trước lần cheat.</summary>
    Reset = 0,
    /// <summary>Làm héo cây (Crop.Kill): người cheat mất cả hạt giống và công trồng.</summary>
    Kill = 1,
}
