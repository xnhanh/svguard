using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>Tham số phát hiện. Là phần "Detection" trong config.json của mod.</summary>
public sealed class GuardOptions
{
    // --- Khớp nguồn ---
    /// <summary>Số tick một sự kiện chưa ghép được nguồn được chờ trước khi tính điểm (bù độ trễ mạng).</summary>
    public int GraceTicks { get; set; } = 120;
    /// <summary>Số tick một nguồn hợp lệ (đồ vừa mất, tiền vừa tiêu, đồ vừa rời rương) còn dùng để ghép.</summary>
    public int CreditTtlTicks { get; set; } = 300;
    /// <summary>Tiền thu được tối đa so với giá trị đồ vừa bán (tính cả nghề nghiệp, chất lượng).</summary>
    public double SaleMultiplierMax { get; set; } = 1.6;
    /// <summary>Giá trị đồ nhận được tối đa so với giá trị đồ mất đi (chế tạo, nấu ăn, tái chế).</summary>
    public double ExchangeFactor { get; set; } = 3.0;
    /// <summary>Giá trị đồ nhận được tối đa so với số tiền vừa tiêu (mua đồ).</summary>
    public double PurchaseFactor { get; set; } = 1.25;
    /// <summary>Tiền thu được tối đa so với giá trị đồ trong thùng giao hàng cuối ngày.</summary>
    public double PayoutFactor { get; set; } = 1.15;

    /// <summary>Hạn mức giá trị đồ kiếm được khi chơi (chặt cây, đập đá, hái lượm) coi là nguồn hợp lệ, tối đa tại một thời điểm.</summary>
    public double GatherAllowanceCapacity { get; set; } = 1500;
    /// <summary>Hạn mức hồi lại mỗi giây (giá trị gold). Đặt 0 để tắt nguồn này.</summary>
    public double GatherAllowancePerSecond { get; set; } = 50;

    // --- Hủy ngầm kết quả gian lận (tùy chọn, mặc định tắt) ---
    /// <summary>
    /// Bật: khi một người đạt mức đủ cao và luật xác định được phần gian lận (tiền, đồ, Đá quý Qi, cấp kỹ năng), host hủy đúng phần đó
    /// sau một khoảng trễ ngẫu nhiên, không báo cho người chơi. Mặc định tắt: chỉ quan sát.
    /// </summary>
    public bool EnableStealthRevert { get; set; } = false;
    /// <summary>Mức tối thiểu của người chơi (tại lúc phát hiện) mới được hủy. Tránh hủy vì một phát hiện lẻ có thể là bắt nhầm.</summary>
    public ScoreLevel RevertMinLevel { get; set; } = ScoreLevel.High;
    /// <summary>Phát hiện phải đáng ít nhất chừng này điểm mới được hủy.</summary>
    public double RevertMinPoints { get; set; } = 10;
    /// <summary>Hủy sau một khoảng trễ ngẫu nhiên trong khoảng này (giây) để không dính với hành động gian lận.</summary>
    public int RevertDelayMinSeconds { get; set; } = 20;
    public int RevertDelayMaxSeconds { get; set; } = 90;
    /// <summary>Tối đa số lần hủy cho mỗi người trong một ngày chơi (chặn hủy hàng loạt nếu có lỗi bắt nhầm).</summary>
    public int RevertMaxPerFarmerPerDay { get; set; } = 6;
    /// <summary>Số lần liên tiếp phần vừa hủy hiện lại ngay (trong RevertIneffectiveWindowSeconds) thì coi là máy người chơi ghi đè và ngừng hủy loại đó tới hết ngày game.</summary>
    public int RevertOverwriteLimit { get; set; } = 3;
    /// <summary>
    /// Gom khoản nhỏ: phát hiện chưa đủ để hủy (người đó chưa tới mức, hoặc khoản nhỏ) được gom trong khoảng này (giây, mặc định 15 phút);
    /// khi người đó tới mức thì hủy gộp toàn bộ khoản đã gom. Chặn cheat chia nhỏ như cộng 100g liên tục.
    /// </summary>
    public int RevertPoolWindowSeconds { get; set; } = 900;
    /// <summary>
    /// Loại được phép hủy (tên của RevertKind). Mặc định chỉ "Money": tiền nằm trong gốc đồng bộ của đội (team) nên host sửa được và máy farmhand nhận.
    /// Đồ, Đá quý Qi và cấp kỹ năng nằm trong gốc Farmer do chính máy farmhand giữ; host chỉ sửa được bản sao trên host (game không gửi thay đổi
    /// đó cho farmhand), nên hủy từ host là vô tác dụng và làm lệch dữ liệu. Chỉ thêm các loại này khi đã có mod đồng hành phía người chơi.
    /// </summary>
    public List<string> RevertKinds { get; set; } = new() { "Money" };
    /// <summary>Phần gian lận hiện lại trong khoảng này (giây) sau khi đã hủy nghĩa là máy người chơi ghi đè: dừng hủy với người đó.</summary>
    public int RevertIneffectiveWindowSeconds { get; set; } = 5;
    /// <summary>
    /// Trừ dần nợ: phần tiền gian lận mà người chơi đã tiêu mất trước khi host kịp hủy (hủy chỉ lấy lại được số còn trong ví) trở thành nợ, và được
    /// trừ vào các lần tiền vào sau này của người đó cho tới khi hết nợ. Chỉ ví riêng, không bao giờ làm tiền âm. Chỉ có tác dụng khi bật hủy ngầm.
    /// </summary>
    public bool EnableRevertDebt { get; set; } = true;
    /// <summary>Phần trăm mỗi khoản tiền vào được dùng để trừ nợ (mặc định 50: người chơi vẫn giữ nửa số tiền kiếm được; 100 là trừ hết).</summary>
    public int RevertDebtPercentOfGain { get; set; } = 50;
    /// <summary>Mức tiền tối thiểu luôn để lại trong ví khi trừ nợ, để người chơi còn mua được hạt giống, thức ăn (mặc định 300g; 0 là không chừa).</summary>
    public int RevertDebtKeepMoney { get; set; } = 300;
    /// <summary>Phí phạt cộng một lần vào nợ khi nợ được tạo, tính theo phần trăm của phần chưa hủy được (mặc định 10; 0 là không phạt).</summary>
    public int RevertDebtPenaltyPercent { get; set; } = 10;
    /// <summary>Lãi cộng vào nợ còn lại mỗi cuối ngày game, phần trăm (mặc định 0 là tắt).</summary>
    public int RevertDebtDailyInterestPercent { get; set; } = 0;
    /// <summary>Tổng phí phạt và lãi không vượt tỉ lệ này của phần gốc, để nợ không phình mãi (mặc định 30 nghĩa là tối đa thêm 30% gốc).</summary>
    public int RevertDebtMaxExtraPercent { get; set; } = 30;
    /// <summary>Cuối ngày game, nếu người đó có kiếm tiền, phải trả ít nhất phần trăm này của số đã kiếm trong ngày (tính cả phần đã trừ lúc nhận), nhưng vẫn chừa mức tối thiểu. Mặc định 0 là tắt.</summary>
    public int RevertDebtDayEndMinPercent { get; set; } = 0;

    // --- Kỹ năng ---
    public bool EnableSkillRule { get; set; } = true;
    /// <summary>Điểm cho mỗi cấp kỹ năng vượt quá cấp mà điểm kinh nghiệm cho phép (cấp tăng mà kinh nghiệm không tăng theo).</summary>
    public double SkillPointsPerLevel { get; set; } = 10;
    /// <summary>Kinh nghiệm tăng nhiều hơn mức này giữa hai lần chụp (0,5 giây) là bất thường.</summary>
    public int SkillXpJumpLimit { get; set; } = 1500;
    /// <summary>Số kinh nghiệm tăng bất thường tương ứng một điểm.</summary>
    public double SkillXpPerPoint { get; set; } = 150;
    /// <summary>Chờ cấp và kinh nghiệm (hai trường đồng bộ riêng) cùng tới trước khi tính điểm.</summary>
    public int SkillGraceTicks { get; set; } = 120;

    // --- Di chuyển ---
    public bool EnableMovementRule { get; set; } = true;
    /// <summary>Tốc độ chạy tối đa hợp lệ, pixel mỗi tick (công thức game: (5 + buff) x 1,1; chạy thường 5,5; thức ăn tối đa khoảng 9). Mặc định 10.</summary>
    public double MaxSpeedPxPerTick { get; set; } = 10;
    /// <summary>Tốc độ tối đa khi cưỡi ngựa ((5 + 4,6 + buff) x 1,1; ngựa thường khoảng 10,6, tối đa hợp lệ khoảng 15). Mặc định 16.</summary>
    public double MaxMountedSpeedPxPerTick { get; set; } = 16;
    /// <summary>Số lần chụp liên tiếp vượt tốc độ tối đa thì mới cộng điểm.</summary>
    public int SpeedStreak { get; set; } = 4;
    public double SpeedPoints { get; set; } = 4;
    /// <summary>Di chuyển nhanh hơn mức này (pixel mỗi tick) trong cùng địa điểm coi là dịch chuyển.</summary>
    public double TeleportPxPerTick { get; set; } = 40;
    /// <summary>Khoảng cách tối thiểu (ô) của một lần dịch chuyển, để tránh nhiễu khi hai lần chụp quá gần nhau.</summary>
    public double TeleportMinTiles { get; set; } = 6;
    public double TeleportPoints { get; set; } = 3;
    /// <summary>Số lần chụp liên tiếp đứng trong tường mà vẫn di chuyển thì mới cộng điểm.</summary>
    public int WallStreak { get; set; } = 4;
    public double WallPoints { get; set; } = 2;
    /// <summary>Luật buff tốc độ: đọc thẳng buff tốc độ của farmhand (đồng bộ lên host), không phụ thuộc vị trí hay lag. Bật khi luật di chuyển bật.</summary>
    public bool EnableBuffSpeedRule { get; set; } = true;
    /// <summary>Tổng buff tốc độ hợp lệ tối đa. Thức ăn, đồ uống và vài buff sự kiện cộng lại khoảng 4; menu cheat đặt tới 10. Mặc định 6.</summary>
    public double BuffSpeedMax { get; set; } = 6;
    public double BuffSpeedPoints { get; set; } = 4;
    /// <summary>Nhắc lại cảnh báo buff tốc độ sau chừng này giây nếu vẫn còn vượt mức.</summary>
    public int BuffSpeedRepeatSeconds { get; set; } = 30;
    /// <summary>Điểm cho mỗi mã buff lạ (một lần mỗi mã, mỗi người). Có thể là mod hợp lệ nên mặc định chỉ 1 điểm.</summary>
    public double BuffUnknownIdPoints { get; set; } = 1;

    // --- Phạt tiền cho cheat di chuyển (tùy chọn, mặc định tắt) ---
    // Host không thể kéo người chơi về hay xóa buff (vị trí và buff thuộc máy người chơi). Cái duy nhất host làm được là phạt tiền qua hệ thống nợ.
    /// <summary>Bật phạt tiền: mỗi lần bị bắt dịch chuyển, chạy nhanh hoặc buff tốc độ quá mức ở mức đủ cao thì cộng một khoản nợ, trừ dần như khoản vay. Chỉ ví riêng. Không phải hủy di chuyển.</summary>
    public bool EnableMovementFine { get; set; } = false;
    /// <summary>Số tiền phạt mỗi lần bị bắt.</summary>
    /// <summary>Tiền phạt mỗi lần bị bắt, theo từng loại vi phạm (0 là không phạt loại đó). Cần bật <see cref="EnableMovementFine"/> (công tắc chung). Mặc định: cheat di chuyển và buff tốc độ 50 g, cây lớn giữa ngày 10 g, các luật khác 0.</summary>
    public int FineGoldMovement { get; set; } = 50;
    public int FineGoldCrop { get; set; } = 10;
    public int FineGoldEnergy { get; set; } = 0;
    public int FineGoldFriendship { get; set; } = 0;
    public int FineGoldWater { get; set; } = 0;
    public int FineGoldTool { get; set; } = 0;
    public int FineGoldProfession { get; set; } = 0;
    public int FineGoldIridium { get; set; } = 0;
    /// <summary>Mức phạt chung cho mọi luật chưa có mức riêng (FineGold... bằng 0). 0 là không phạt.</summary>
    public int FineGoldAll { get; set; } = 0;
    public int FineGoldMachine { get; set; } = 0;
    public int FineGoldBackpack { get; set; } = 0;
    public int FineGoldAnimal { get; set; } = 0;
    public int FineGoldBuild { get; set; } = 0;
    public int FineGoldHouse { get; set; } = 0;
    /// <summary>Chỉ phạt khi điểm nghi ngờ của người đó đã tới mức này (tránh phạt nhầm khi chỉ một lần bắt đơn lẻ).</summary>
    public ScoreLevel MovementFineMinLevel { get; set; } = ScoreLevel.High;
    /// <summary>Tối đa số lần phạt cho mỗi người, mỗi loại vi phạm, mỗi ngày game.</summary>
    public int MovementFineMaxPerDay { get; set; } = 20;
    /// <summary>Hai lần phạt cùng loại cho cùng một người cách nhau ít nhất chừng này giây, để một lần hack kéo dài không bị phạt dồn liên tục.</summary>
    public int MovementFineCooldownSeconds { get; set; } = 30;

    // --- Luật mới: năng lượng, thân thiết NPC, cây lớn nhanh ---
    // Máu (Farmer.health) không được đồng bộ về host nên không thể phát hiện máu vô hạn.
    public bool EnableEnergyRule { get; set; } = true;
    /// <summary>Số lần chụp liên tiếp đang dùng công cụ tốn năng lượng mà năng lượng vẫn đầy thì mới cộng điểm (dùng một lần là năng lượng tụt ngay).</summary>
    public int EnergyStreak { get; set; } = 8;
    public double EnergyPoints { get; set; } = 3;

    public bool EnableFriendshipRule { get; set; } = true;
    /// <summary>Điểm thân thiết với một NPC tăng nhiều hơn mức này giữa hai lần chụp là bất thường (250 điểm một tim; quà sinh nhật được yêu thích tối đa khoảng 960).</summary>
    public int FriendshipJumpMax { get; set; } = 1000;
    /// <summary>Từng NPC tăng từ mức này trở lên cùng lúc với từ ba NPC trở lên là bất thường (đặt tim hàng loạt).</summary>
    public int FriendshipManyNpcMin { get; set; } = 250;
    public int FriendshipManyNpcCount { get; set; } = 3;
    /// <summary>Tổng điểm tăng với một NPC trong một ngày game vượt mức này là bất thường (quà 960 cộng trò chuyện 20 và sự kiện khoảng 250 mỗi tim).</summary>
    public int FriendshipDayMax { get; set; } = 1800;
    public double FriendshipPoints { get; set; } = 3;

    public bool EnableCropGrowthRule { get; set; } = true;
    /// <summary>Mỗi lần chụp phát hiện cây lớn giữa ngày (giai đoạn lớn chỉ đổi lúc qua ngày) cộng chừng này điểm cho người đứng ở đó.</summary>
    public double CropGrowthPoints { get; set; } = 6;

    // Phạt tiền thêm cho các luật mới (cần bật EnableMovementFine, là công tắc chung của phạt tiền). Mặc định tắt.

    // --- Luật mới (đợt 2): hủy cây, tự tưới nước, nâng cấp công cụ, nghề, Iridium ---
    /// <summary>Hủy ngầm cây lớn giữa ngày: đặt lại giai đoạn lớn trên bản đồ host. Chỉ khi quy được cho một người, người đó ở mức RevertMinLevel và bật hủy ngầm. Mặc định tắt.</summary>
    public bool RevertCropGrowth { get; set; } = false;
    /// <summary>Cách hủy cây lớn giữa ngày: Reset đặt lại giai đoạn lớn, Kill làm héo đúng những cây vừa bị cheat (chỉ cây của người đó, không đụng cây khác trên nông trại chung).</summary>
    public CropRevertMode CropRevertMode { get; set; } = CropRevertMode.Reset;
    /// <summary>Phạt mỗi cây cheat mà host không hủy được (bị thu hoạch hay đổi mất trước giờ hủy, để lách): cộng vào nợ theo khoản vay. Mặc định tắt.</summary>
    public bool FineLostCrops { get; set; } = false;
    /// <summary>Thu nợ thẳng từ ví: mọi nợ (phạt, phần gian lận đã tiêu mất) bị trừ từ phần tiền trong ví vượt mức chừa lại (RevertDebtKeepMoney) ngay mỗi lần chụp, kể cả tiền có sẵn lúc vào ván, tới khi hết nợ. Tắt thì nợ chạy như khoản vay: chỉ trừ một phần (RevertDebtPercentOfGain) của mỗi khoản tiền vào sau này.</summary>
    public bool FineTakeFromWallet { get; set; } = true;
    public int LostCropFineGold { get; set; } = 80;

    // --- Hình phạt tự nhiên lên đồ của người cheat (mặc định tắt): máy, cây và vật nuôi do chính họ đặt/trồng/nuôi ---
    // Chỉ đụng đồ có chủ xác định được (Object.owner của máy, FarmAnimal.ownerID, cây do mod ghi lại người trồng). Người chơi khác không bị gì.
    /// <summary>Hình phạt áp khi người đó đang ở mức này trở lên và còn bị bắt (mỗi lần có phát hiện làm mới thời hạn).</summary>
    public ScoreLevel PenaltyMinLevel { get; set; } = ScoreLevel.High;
    /// <summary>Hình phạt còn hiệu lực chừng này ngày game sau lần bị bắt gần nhất.</summary>
    public int PenaltyDays { get; set; } = 3;
    /// <summary>Máy chế biến do người cheat đặt chạy chậm hơn.</summary>
    public bool PenaltySlowMachines { get; set; } = false;
    /// <summary>Máy chạy mất thêm chừng này phần trăm thời gian mỗi lượt.</summary>
    public int MachineSlowPercent { get; set; } = 30;
    /// <summary>Cây do người cheat trồng đôi khi không lớn qua đêm.</summary>
    public bool PenaltySlowCrops { get; set; } = false;
    /// <summary>Mỗi đêm mỗi cây của họ có chừng này phần trăm khả năng không lớn.</summary>
    public int CropSkipChancePercent { get; set; } = 30;
    /// <summary>Vật nuôi của người cheat bị giảm tâm trạng và tình cảm mỗi đêm (sản phẩm chất lượng thấp hơn, ít sản phẩm hơn).</summary>
    public bool PenaltyHurtAnimals { get; set; } = false;
    /// <summary>Số điểm tâm trạng và tình cảm trừ mỗi đêm.</summary>
    public int AnimalPenaltyPoints { get; set; } = 25;

    // --- Nguồn hợp lệ do NPC trao tận tay (sự kiện cốt truyện) và ví chung ---
    /// <summary>Khi người chơi vừa xem một sự kiện cốt truyện (eventsSeen tăng), cho phép một phần đồ và tiền không rõ nguồn trong vài chục giây: NPC thường trao quà hay tiền ngay trong sự kiện, chạy trên máy người chơi nên host không thấy.</summary>
    public bool EnableEventRewardCredit { get; set; } = true;
    public double EventRewardItemValue { get; set; } = 2500;
    public int EventRewardMoney { get; set; } = 2500;
    public int EventRewardTtlSeconds { get; set; } = 120;
    /// <summary>Ví chung: khoản tiền chung tăng không ghép được nguồn (bán đồ, giao hàng của mọi người kể cả host) từ mức này trở lên thì cảnh báo host (không biết ai làm nên không cộng điểm ai). 0 là tắt.</summary>
    public int TeamMoneyAlertMinGold { get; set; } = 10000;

    // --- Theo dõi đồ cheat chuyển qua rương ---
    /// <summary>Theo dõi rương trên bản đồ host: đồ vừa bị luật tạo đồ báo là không rõ nguồn mà người đó cất vào rương thì ghi nhận (đồ cheat đem bỏ rương không thành "sạch"), và việc cất không bị tính là bán đồ cho sổ cái.</summary>
    public bool EnableChestWatch { get; set; } = true;
    /// <summary>Đồ bị báo không rõ nguồn được coi là "dính cheat" trong chừng này giây (kể từ lúc bị báo) để nhận ra khi người đó cất vào rương.</summary>
    public int TaintTtlSeconds { get; set; } = 1800;
    /// <summary>Lấy lại đồ dính cheat khỏi rương (rương nằm trên bản đồ host nên host sửa được) sau trễ ngẫu nhiên. Chỉ khi bật hủy ngầm (công tắc chung, mặc định tắt) và người đó đã tới mức RevertMinLevel; mỗi người tối đa RevertMaxPerFarmerPerDay x 5 lần mỗi ngày. Khi bật hủy ngầm thì mục này bật sẵn.</summary>
    public bool RevertTaintedChestItems { get; set; } = true;

    // --- Danh sách mod được phép ---
    // Người chơi cài mod hợp lệ làm đổi tiền, đồ, tốc độ, cây... có thể bị luật bắt nhầm. Mỗi mục: mã mod (UniqueID) và các nhóm luật bỏ qua cho người cài mod đó
    // (di-chuyen, cay, tien, do, da-quy-qi, nang-luong, than-thiet, cong-cu, ky-nang, hoặc all, hoặc mã luật trực tiếp). Mã mod do máy người chơi tự báo nên cheat
    // có thể giả mạo; người có công cụ cheat trong danh sách mod không được miễn luật nào.
    public bool EnableAllowedMods { get; set; } = true;
    public Dictionary<string, List<string>> AllowedMods { get; set; } = new()
    {
        // Tractor Mod: máy kéo là ngựa nhanh (di-chuyen), dụng cụ tưới và thu hoạch cả vùng (cay) và theo cấu hình mặc định không tốn năng lượng (nang-luong).
        ["Pathoschild.TractorMod"] = new() { "di-chuyen", "cay", "nang-luong" },
        // Stardew Valley Expanded: thêm nhiệm vụ, cửa hàng, vật phẩm và thưởng tiền mà mod không biết là nguồn hợp lệ.
        ["FlashShifter.StardewValleyExpandedCP"] = new() { "tien", "do" },
    };

    public bool EnableAutoWaterRule { get; set; } = false;
    /// <summary>Số ô đất tự nhiên được tưới giữa ngày mà không ai dùng bình tưới trong vài giây gần đó thì bất thường (bình tưới ra nước chỉ vài ô một lần; tưới nước thật chỉ xảy ra bằng bình, mưa và vòi phun chỉ lúc qua ngày).</summary>
    public int AutoWaterMinTiles { get; set; } = 8;
    /// <summary>Dù có người cầm bình tưới, một lần chụp mà hơn chừng này ô được tưới cũng là bất thường.</summary>
    public int AutoWaterMaxWithCan { get; set; } = 45;
    public double AutoWaterPoints { get; set; } = 6;

    public bool EnableToolUpgradeRule { get; set; } = false;
    public double ToolUpgradePoints { get; set; } = 4;

    public bool EnableProfessionRule { get; set; } = false;
    public double ProfessionPoints { get; set; } = 5;

    public bool EnableIridiumRule { get; set; } = false;
    /// <summary>Số món Iridium tăng nhanh từ mức này trong một lần chụp, cộng với đồ không rõ nguồn do luật tạo đồ báo, thì cộng thêm điểm.</summary>
    public int IridiumBurst { get; set; } = 12;
    public double IridiumPoints { get; set; } = 3;

    // --- Luật "kết quả không qua đường hợp lệ của game": máy chạy nhanh, túi đồ, vật nuôi, xây nhanh, nâng nhà ---
    public bool EnableFastMachineRule { get; set; } = false;
    /// <summary>Máy được phép giảm thời gian chờ nhiều hơn giờ game trôi chừng này phút (làm tròn của game, sự kiện đẩy giờ) trước khi bị nghi.</summary>
    public int MachineFastSlackMinutes { get; set; } = 20;
    public double FastMachinePoints { get; set; } = 3;
    public bool EnableBackpackRule { get; set; } = false;
    /// <summary>Tiền phải giảm đúng giá Pierre trong chừng này giây trước khi túi to ra.</summary>
    public int BackpackPriceWindowSeconds { get; set; } = 30;
    public double BackpackPoints { get; set; } = 5;
    public bool EnableAnimalFriendshipRule { get; set; } = false;
    /// <summary>Tình cảm một con vật nuôi tăng từ mức này trong vài giây thì bị nghi (vuốt tối đa 30, cho ăn 16 mỗi ngày).</summary>
    public int AnimalFriendshipJump { get; set; } = 60;
    public double AnimalFriendshipPoints { get; set; } = 3;
    public bool EnableFastBuildRule { get; set; } = false;
    public double FastBuildPoints { get; set; } = 4;
    public bool EnableHouseUpgradeRule { get; set; } = false;
    public double HouseUpgradePoints { get; set; } = 5;

    // --- Tính năng thử nghiệm (có thể bắt nhầm): mặc định tắt, chỉ ghi nhật ký ---
    /// <summary>Vận may chung đổi giữa ngày (team.sharedDailyLuck). Chưa kiểm chứng farmhand ghi được vào trường này; không quy được cho ai.</summary>
    public bool EnableLuckAlertRule { get; set; } = false;
    /// <summary>Luật thử nghiệm có được cộng điểm nghi ngờ và phạt như luật thường không. Tắt: chỉ ghi nhật ký.</summary>
    public bool ExperimentalCountsScore { get; set; } = false;
    /// <summary>Host tự bật: khi luật thử nghiệm bắt máy chạy nhanh thì đặt lại số phút chờ của máy đó về mức dự kiến (host sửa được vì máy nằm trên bản đồ của host). Có thể bắt nhầm; cheat áp lại mỗi khung hình thì mod ngừng sau RevertOverwriteLimit lần.</summary>
    public bool ReactFastMachine { get; set; } = false;
    /// <summary>Host tự bật: khi luật thử nghiệm bắt tình cảm vật nuôi tăng vọt thì đưa tình cảm về mức trước đó.</summary>
    public bool ReactAnimalFriendship { get; set; } = false;
    /// <summary>Tối đa số lần sửa thế giới mỗi người mỗi ngày game (chặn hỏng hàng loạt nếu bắt nhầm).</summary>
    public int WorldFixMaxPerDay { get; set; } = 50;

    /// <summary>Phạt cả các luật tưới nước, nâng cấp công cụ, nghề và Iridium (cần bật phạt tiền chung). Mặc định tắt.</summary>


    // --- Địa điểm và geode ---
    /// <summary>
    /// Bật (mặc định): hạn mức thu thập và hệ số "đồ kiếm được khi chơi" chỉ áp ở nơi món đó kiếm được (ngoài trời, trong mỏ;
    /// nông sản mọi nơi). Tắt: áp mọi nơi như bản cũ.
    /// </summary>
    public bool GatherAllowanceByLocation { get; set; } = true;
    /// <summary>Giá trị tối thiểu (mỗi món) để khoáng sản/đá quý không còn dùng hệ số CommonItemWeight. Kim cương 750, Ruby 250, Thạch anh lửa 100.</summary>
    public double MineralFullWeightMinUnitValue { get; set; } = 100;
    /// <summary>Số tick nguồn "geode vừa mất" còn dùng được (người chơi có thể cầm đồ chưa lấy khỏi menu Clint khá lâu).</summary>
    public int GeodeCreditTtlTicks { get; set; } = 3600;
    /// <summary>Mỗi geode vừa mất cho phép nhận tối đa chừng này món (mỗi lần đập ra một chồng, tối đa 20).</summary>
    public int GeodeUnitsPerGeode { get; set; } = 20;
    /// <summary>Mỗi geode vừa mất cho phép nhận tối đa chừng này giá trị (Mảnh Ngũ sắc 2000 là món đắt nhất geode cho ra).</summary>
    public double GeodeValuePerGeode { get; set; } = 2000;

    // --- Óc chó vàng (số chung của đội, chỉ cảnh báo host, không cộng điểm cho ai) ---
    /// <summary>Bật theo dõi Óc chó vàng của đội.</summary>
    public bool EnableWalnutMonitor { get; set; } = true;
    /// <summary>
    /// Tổng Óc chó đã tìm thấy lớn nhất còn hợp lệ. Game dừng cộng khi tìm thấy ≥ 130, nhưng chồng cuối có thể nhiều nhất 6 quả
    /// (phần thưởng Field Office) nên tối đa hợp lệ là 135.
    /// </summary>
    public int WalnutMaxFound { get; set; } = 135;
    /// <summary>Số quả cho phép không có dấu vết trong game (đào bí mật, khỉ đột...), vì bảng dấu vết không đầy đủ.</summary>
    public int WalnutKeylessAllowance { get; set; } = 12;
    /// <summary>Số quả vượt dấu vết tối thiểu mới cảnh báo.</summary>
    public int WalnutSlack { get; set; } = 2;
    /// <summary>Số tick chờ dấu vết tới trước khi cảnh báo (số tìm thấy và dấu vết nằm ở hai trường đồng bộ khác nhau).</summary>
    public int WalnutGraceTicks { get; set; } = 600;
    /// <summary>Số quả của mỗi dấu vết trong collectedNutTracker (mặc định 1 quả). Đã đọc từ mã 1.6.15.</summary>
    public Dictionary<string, int> WalnutKeyWeights { get; set; } = new()
    {
        ["IslandCenterSkeletonRestored"] = 6,
        ["IslandSnakeRestored"] = 3,
        ["IslandWestCavePuzzle"] = 3,
        ["BananaShrine"] = 3,
        ["IslandGourmand1"] = 5,
        ["IslandGourmand2"] = 5,
        ["IslandGourmand3"] = 5,
    };

    // --- Nguồn từ máy người chơi (thư, rương câu cá, hộp bí ẩn) ---
    /// <summary>Một hộp bí ẩn vừa mất cho phép nhận tối đa chừng này giá trị (món đắt nhất: Magic Rock Candy và Treasure Chest, 5.000g).</summary>
    public double MysteryBoxValuePerBox { get; set; } = 5200;
    /// <summary>Một rương kho báu câu cá (rương mở ra tối đa vài món, có thể 5 thỏi Iridium, ngọc trai...) cho phép nhận tối đa chừng này món.</summary>
    public int FishingTreasureUnits { get; set; } = 40;
    /// <summary>... và tối đa chừng này giá trị.</summary>
    public double FishingTreasureValue { get; set; } = 9000;
    /// <summary>Số tick nguồn rương câu cá còn dùng được (từ lúc cá lên bờ tới lúc mở rương và lấy đồ).</summary>
    public int FishingTreasureTtlTicks { get; set; } = 5400;
    /// <summary>Số tick đồ đính kèm thư còn dùng được (người chơi đọc thư rồi mới bấm lấy đồ, có thể lâu).</summary>
    public int MailItemTtlTicks { get; set; } = 10800;

    // --- Đá quý của Qi ---
    /// <summary>Số tick một khoản Đá quý tăng được chờ nguồn hợp lệ (lâu hơn <see cref="GraceTicks"/> vì bắt nhầm ở đây đắt hơn).</summary>
    public int QiGemGraceTicks { get; set; } = 300;
    /// <summary>Số tick một nguồn Đá quý hợp lệ (xong đơn Qi, sự kiện đội) còn dùng để ghép.</summary>
    public int QiGemCreditTtlTicks { get; set; } = 600;
    /// <summary>
    /// Hạn mức nhỏ cho Đá quý nhặt từ đồ rơi (quái, thùng) mà host không kịp thấy trên mặt đất giữa hai lần chụp
    /// (nam châm, nhặt rất nhanh). Dung lượng tối đa, tính bằng viên.
    /// </summary>
    public double QiGemLootAllowanceCapacity { get; set; } = 3;
    /// <summary>Hạn mức nhặt hồi lại mỗi giây (viên). Đặt 0 để tắt nguồn này.</summary>
    public double QiGemLootAllowancePerSecond { get; set; } = 0.05;
    /// <summary>
    /// Hạn mức nhặt nhỏ chỉ áp khi farmhand đứng ở địa điểm có tên bắt đầu bằng một trong các tiền tố này.
    /// Mặc định "UndergroundMine": cả Mỏ lẫn Hang Sọ (cùng là MineShaft, tên UndergroundMine{tầng}). Danh sách rỗng = áp mọi nơi. Chỉ có tác dụng khi <see cref="QiGemLootAllowanceMinesOnly"/> bật.
    /// </summary>
    public List<string> QiGemLootAllowanceLocationPrefixes { get; set; } = new() { "UndergroundMine" };
    /// <summary>
    /// Bật (mặc định): hạn mức nhặt lẻ chỉ áp trong mỏ (theo tiền tố ở trên). Tắt: áp ở mọi nơi, kể cả trang trại, thị trấn
    /// (an toàn hơn trước bắt nhầm, nhưng cheat vài viên lẻ ở đâu cũng lọt).
    /// </summary>
    public bool QiGemLootAllowanceMinesOnly { get; set; } = true;

    // --- Chấm điểm ---
    /// <summary>Điểm cho mỗi viên Đá quý tăng không rõ nguồn.</summary>
    public double QiGemPointsPerGem { get; set; } = 0.5;
    public double MoneyGoldPerPoint { get; set; } = 500;
    public double ItemGoldPerPoint { get; set; } = 500;
    /// <summary>Giá trị tối thiểu tính cho mỗi món (để đồ giá 0 như công cụ vẫn bị tính).</summary>
    public double ItemMinUnitValue { get; set; } = 20;
    /// <summary>Hệ số cho đồ kiếm được ngẫu nhiên khi chơi (nông sản, cá, khoáng sản, gỗ đá...).</summary>
    public double CommonItemWeight { get; set; } = 0.15;
    /// <summary>Số lượng tối đa của một loại đồ phổ biến còn được coi là "một mẻ" hợp lý. Phần vượt quá tính hệ số 1.</summary>
    public int CommonBurstCount { get; set; } = 40;
    /// <summary>Hệ số riêng theo id đồ, ví dụ "(O)74" (Prismatic Shard) nặng hơn.</summary>
    public Dictionary<string, double> ItemWeightOverrides { get; set; } = new()
    {
        ["(O)74"] = 3.0,   // Prismatic Shard
        ["(O)337"] = 1.5,  // Iridium Bar
    };

    public double HalfLifeSeconds { get; set; } = 600;
    public double LowThreshold { get; set; } = 5;
    public double MediumThreshold { get; set; } = 15;
    public double HighThreshold { get; set; } = 40;
    public double VeryHighThreshold { get; set; } = 100;
    /// <summary>Điểm cộng dồn trong một ngày game được so với ngưỡng nhân hệ số này.</summary>
    public double DayScoreFactor { get; set; } = 3.0;

    // --- Bật tắt luật ---
    public bool EnableMoneyCreationRule { get; set; } = true;
    public bool EnableItemCreationRule { get; set; } = true;
    public bool EnableQiGemRule { get; set; } = true;
}
