using System;
using System.Collections.Generic;
using System.Linq;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

internal enum OptionKind { Section, Paragraph, Bool, Number, Choice }

/// <summary>Một dòng của menu cài đặt, không phụ thuộc cách vẽ: dùng chung cho menu tự vẽ và cho Generic Mod Config Menu.</summary>
internal sealed class OptionDef
{
    public OptionKind Kind;
    /// <summary>Nhãn ngắn, tiếng Việt thường ngày.</summary>
    public string Label = "";
    /// <summary>Một câu giải thích hiện ở thanh gợi ý khi rê chuột hoặc chọn dòng.</summary>
    public string Tip = "";
    /// <summary>Tab chứa dòng này trong menu tự vẽ (GMCM bỏ qua).</summary>
    public string Tab = "";
    /// <summary>Đơn vị hiện sau số (tick, giây, g, điểm, viên...).</summary>
    public string Unit = "";
    /// <summary>Dòng tiêu đề nhóm nhỏ hay dòng thường dễ gây hại (hiện nhãn đỏ).</summary>
    public bool Danger;
    /// <summary>Không rỗng: bật dòng này (Bool) là tính năng thử nghiệm; menu hỏi lại một lần bằng câu này trước khi bật, và lúc Lưu mod ghi cảnh báo vào log.</summary>
    public string? RiskText;

    public Func<bool>? GetBool;
    public Action<bool>? SetBool;

    public Func<double>? GetNum;
    public Action<double>? SetNum;
    public double Min, Max, Step;
    public bool IsInt;

    /// <summary>Chữ hiển thị theo ngôn ngữ đang chọn (Label vẫn là định danh tiếng Việt của dòng).</summary>
    public string Text => OptionTexts.Label(Label);
    public string TipText => OptionTexts.Tip(Label, Tip);
    public string UnitText => OptionTexts.Unit(Unit);

    public Func<string>? GetChoice;
    public Action<string>? SetChoice;
    public string[] Choices = Array.Empty<string>();
    public Func<string, string> ChoiceLabel = s => s;

    public string FormatNumber(double v) => IsInt ? ((long)Math.Round(v)).ToString() : v.ToString("0.##");

    /// <summary>Giá trị hiện tại dạng chữ để hiển thị và so sánh.</summary>
    public string ValueText() => Kind switch
    {
        OptionKind.Bool => GetBool!() ? Loc.T("Bật", "On") : Loc.T("Tắt", "Off"),
        OptionKind.Number => FormatNumber(GetNum!()) + (Unit.Length > 0 ? " " + UnitText : ""),
        OptionKind.Choice => ChoiceLabel(GetChoice!()),
        _ => "",
    };

    /// <summary>Giá trị thô để so sánh hai cấu hình (bản nháp, mặc định, đang dùng).</summary>
    public string RawValue() => Kind switch
    {
        OptionKind.Bool => GetBool!().ToString(),
        OptionKind.Number => Math.Round(GetNum!(), 4).ToString("R"),
        OptionKind.Choice => GetChoice!(),
        _ => "",
    };

    /// <summary>Đặt lại về giá trị của <paramref name="other"/> (cùng vị trí trong danh sách).</summary>
    public void CopyValueFrom(OptionDef other)
    {
        switch (Kind)
        {
            case OptionKind.Bool: SetBool!(other.GetBool!()); break;
            case OptionKind.Number: SetNum!(other.GetNum!()); break;
            case OptionKind.Choice: SetChoice!(other.GetChoice!()); break;
        }
    }
}

/// <summary>Danh sách tùy chọn của mod. Đọc và ghi qua <paramref name="config"/>, nên dùng được với bản nháp lẫn cấu hình thật.</summary>
internal static class ConfigSchema
{
    public static readonly string[] TabOrder = { "Cơ bản", "Luật", "Phản ứng", "Nâng cao" };

    public static List<OptionDef> Build(Func<ModConfig> config)
    {
        ModConfig C() => config();
        GuardOptions D() => config().Detection;
        var l = new List<OptionDef>();
        string tab = TabOrder[0];

        void Section(string t, string toTab) { tab = toTab; l.Add(new OptionDef { Kind = OptionKind.Section, Label = t, Tab = tab }); }
        void Bool(string label, string tip, Func<bool> get, Action<bool> set, bool danger = false) =>
            l.Add(new OptionDef { Kind = OptionKind.Bool, Label = label, Tip = tip, Tab = tab, GetBool = get, SetBool = set, Danger = danger });
        void Num(string label, string tip, string unit, Func<double> get, Action<double> set, double min, double max, double step, bool isInt = false) =>
            l.Add(new OptionDef { Kind = OptionKind.Number, Label = label, Tip = tip, Tab = tab, Unit = unit, GetNum = get, SetNum = set, Min = min, Max = max, Step = step, IsInt = isInt });
        void Choice(string label, string tip, Func<string> get, Action<string> set, string[] choices, Func<string, string> show) =>
            l.Add(new OptionDef { Kind = OptionKind.Choice, Label = label, Tip = tip, Tab = tab, GetChoice = get, SetChoice = set, Choices = choices, ChoiceLabel = show });

        // ---------------- Tab "Cơ bản": những thứ host hay đổi nhất ----------------
        Section("Cơ bản", TabOrder[0]);
        Choice("Ngôn ngữ / Language", "Ngôn ngữ của menu, nhật ký và thông báo. Tự động: tiếng Việt nếu Windows hoặc game đang dùng tiếng Việt, ngoài ra là tiếng Anh. Language of the menu, log and messages. Auto: Vietnamese if Windows or the game uses Vietnamese, otherwise English.",
            () => C().Language.ToString(), v => C().Language = Enum.Parse<UiLanguage>(v), Enum.GetNames<UiLanguage>(),
            v => v == nameof(UiLanguage.Vietnamese) ? "Tiếng Việt" : v == nameof(UiLanguage.English) ? "English" : "Auto / Tự động");
        Choice("Khi phát hiện gian lận", "Chỉ báo: ghi log và báo lên màn hình host. Báo và nhắn: thêm nhắn riêng cho người chơi từ mức Trung bình.",
            () => C().Mode.ToString(), v => C().Mode = Enum.Parse<GuardMode>(v), Enum.GetNames<GuardMode>(),
            v => v == nameof(GuardMode.Warn) ? Loc.T("Báo và nhắn người chơi", "Report and message players") : Loc.T("Chỉ báo cho host", "Report to host only"));
        Choice("Báo lên màn hình từ mức", "Khi điểm nghi ngờ của ai lên tới mức này, hiện thông báo đỏ trên màn hình host.",
            () => C().HudAlertMinLevel.ToString(), v => C().HudAlertMinLevel = Enum.Parse<ScoreLevel>(v),
            new[] { nameof(ScoreLevel.Low), nameof(ScoreLevel.Medium), nameof(ScoreLevel.High), nameof(ScoreLevel.VeryHigh) },
            v => Messages.LevelName(Enum.Parse<ScoreLevel>(v)));
        Bool("Ghi file log", "Ghi mọi phát hiện và nguồn hợp lệ vào thư mục logs của mod, để xem lại vì sao ai đó bị tính điểm.",
            () => C().WriteLogFile, v => C().WriteLogFile = v);
        Bool("Theo dõi cả host (để thử)", "Chỉ để thử bằng CJB trên chính máy mình, không cần người chơi thứ hai. Nhớ tắt khi chơi thật.",
            () => C().ObserveHostForTesting, v => C().ObserveHostForTesting = v);
        Section("Mod được phép (thêm bớt bằng lệnh: svguard allow)", TabOrder[0]);
        Bool("Bỏ qua luật cho mod hợp lệ", "Người chơi cài mod trong danh sách mod được phép (mặc định có Tractor Mod và Stardew Valley Expanded) sẽ được bỏ qua các luật liên quan, tránh bắt nhầm. Mod cheat không bao giờ được miễn luật. Thêm mod: svguard allow add ModId nhóm. Mã mod do máy người chơi tự báo nên giả được.",
            () => D().EnableAllowedMods, v => D().EnableAllowedMods = v);
        Section("Tần suất", TabOrder[0]);
        Num("Kiểm tra mỗi", "Cứ chừng này thì mod chụp trạng thái người chơi một lần. 60 tick bằng 1 giây. Nhỏ hơn thì phản ứng nhanh hơn nhưng tốn máy hơn.",
            "tick", () => C().SnapshotIntervalTicks, v => C().SnapshotIntervalTicks = (int)v, 10, 300, 5, true);
        Num("Chỉ ghi log từ", "Phát hiện đáng dưới mức điểm này vẫn được cộng điểm nhưng không ghi log (đỡ rối).",
            "điểm", () => C().MinPointsToLog, v => C().MinPointsToLog = v, 0, 10, 0.1);

        // ---------------- Tab "Luật": bật tắt từng thứ mod theo dõi ----------------
        Section("Mod theo dõi những gì", TabOrder[1]);
        Bool("Tiền tự nhiên tăng", "Tiền tăng mà không có đồ bán hay thưởng nào giải thích được.", () => D().EnableMoneyCreationRule, v => D().EnableMoneyCreationRule = v);
        Bool("Đồ tự nhiên xuất hiện", "Đồ vào túi mà không lấy từ rương, máy, đất, cửa hàng hay đổi từ đồ khác.", () => D().EnableItemCreationRule, v => D().EnableItemCreationRule = v);
        Bool("Đá quý của Qi", "Đá quý Qi tăng mà không có đơn Qi hay đồ rơi giải thích được.", () => D().EnableQiGemRule, v => D().EnableQiGemRule = v);
        Bool("Óc chó vàng của đội", "Chỉ cảnh báo host (số chung của đội, không biết ai làm), không cộng điểm cho ai.", () => D().EnableWalnutMonitor, v => D().EnableWalnutMonitor = v);
        Bool("Kỹ năng", "Cấp kỹ năng tăng mà kinh nghiệm không tăng theo, hoặc kinh nghiệm nhảy bất thường.", () => D().EnableSkillRule, v => D().EnableSkillRule = v);
        Bool("Di chuyển", "Dịch chuyển, chạy quá nhanh, đi xuyên tường. Cảnh phim và totem có thể bị tính vài điểm.", () => D().EnableMovementRule, v => D().EnableMovementRule = v);
        Bool("Buff tốc độ (đọc trực tiếp)", "Đọc buff tốc độ của người chơi (đồng bộ lên host): vượt mức hợp lệ hoặc có mã buff lạ thì bị cộng điểm. Chính xác hơn đo vị trí, không bị lag.",
            () => D().EnableBuffSpeedRule, v => D().EnableBuffSpeedRule = v);
        Bool("Năng lượng vô hạn", "Dùng rìu, cuốc, cuốc chim, bình tưới nhiều lần liên tiếp mà năng lượng vẫn đầy. Máu thì mod không kiểm tra được (máu không đồng bộ về host).", () => D().EnableEnergyRule, v => D().EnableEnergyRule = v);
        Bool("Thân thiết NPC tăng vọt", "Điểm thân thiết với NPC tăng vọt, tăng nhiều NPC cùng lúc hoặc tổng quá lớn trong ngày mà không khớp quà, trò chuyện, sự kiện.", () => D().EnableFriendshipRule, v => D().EnableFriendshipRule = v);
        Bool("Cây lớn giữa ngày", "Cây trồng lớn thêm giai đoạn giữa ngày (chỉ đổi lúc qua ngày). Người đứng một mình ở đó bị tính điểm; nhiều người hay có host thì chỉ cảnh báo.", () => D().EnableCropGrowthRule, v => D().EnableCropGrowthRule = v);
        Bool("Mod của người chơi", "Khi người chơi vào ván, xem họ cài mod gì và báo nếu có công cụ cheat. Không cộng điểm.", () => C().CheckPeerMods, v => C().CheckPeerMods = v);
        Bool("Tự tưới nước", "Nhiều ô đất đổi sang đã tưới giữa ngày mà không ai cầm bình tưới (mưa, vòi phun chỉ chạy lúc qua ngày). Người đứng một mình ở đó bị tính điểm.", () => D().EnableAutoWaterRule, v => D().EnableAutoWaterRule = v);
        Bool("Nâng cấp công cụ tức thì", "Công cụ cấp cao hơn mọi cấp đã thấy xuất hiện trong túi mà Clint không có công cụ đó đang nâng cấp. Công cụ chuyển qua rương giữa người chơi cũng giống vậy nên chỉ cộng điểm vừa phải.", () => D().EnableToolUpgradeRule, v => D().EnableToolUpgradeRule = v);
        Bool("Nghề không khớp kỹ năng", "Có nghề cấp 5 mà kỹ năng dưới 5, nghề cấp 10 mà kỹ năng dưới 10 hoặc thiếu nghề gốc, hay hai nghề cùng cấp. Mod thêm nghề có thể bị tính nhầm.", () => D().EnableProfessionRule, v => D().EnableProfessionRule = v);
        Bool("Chất lượng Iridium bất thường", "Số món chất lượng Iridium tăng nhanh cùng lúc có đồ không rõ nguồn do luật tạo đồ báo thì cộng thêm điểm.", () => D().EnableIridiumRule, v => D().EnableIridiumRule = v);
        Bool("Túi đồ to ra không qua Pierre", "Túi đồ to ra mà tiền không giảm đúng giá Pierre (2.000g hay 10.000g) trong ít giây trước.", () => D().EnableBackpackRule, v => D().EnableBackpackRule = v);
        Bool("Công trình xây nhanh", "Số ngày xây hay nâng cấp công trình của Robin giảm giữa ngày (chỉ giảm lúc qua đêm). Công trình của Wizard không tính.", () => D().EnableFastBuildRule, v => D().EnableFastBuildRule = v);
        Bool("Nâng nhà không qua Robin", "Cấp nhà tăng mà không có đơn nâng cấp đang chờ ở Robin.", () => D().EnableHouseUpgradeRule, v => D().EnableHouseUpgradeRule = v);
        Bool("Đồ cheat chuyển qua rương", "Nhận ra người chơi cất vào rương (trên bản đồ host) món đồ vừa bị báo không rõ nguồn: ghi nhật ký, và việc cất không bị tính là bán đồ. Trao tay trực tiếp hay nhiều người đứng gần nhau thì không xác định được nên bỏ qua.", () => D().EnableChestWatch, v => D().EnableChestWatch = v);

        Section("Tính năng thử nghiệm (có thể bắt nhầm, mặc định TẮT)", TabOrder[1]);
        Bool("[Thử nghiệm] Máy chạy nhanh", "Máy chế biến giảm thời gian chờ nhanh hơn giờ game trôi. Có thể bắt nhầm khi có mod hợp lệ đổi tốc độ máy hay sự kiện đẩy giờ. Chỉ ghi nhật ký.", () => D().EnableFastMachineRule, v => D().EnableFastMachineRule = v, danger: true);
        Bool("[Thử nghiệm] Tình cảm vật nuôi tăng vọt", "Tình cảm một con vật nuôi tăng từ 60 điểm trong vài giây. Có thể bắt nhầm khi có mod hợp lệ cộng tình cảm. Chỉ ghi nhật ký.", () => D().EnableAnimalFriendshipRule, v => D().EnableAnimalFriendshipRule = v, danger: true);
        Bool("[Thử nghiệm] Tự sửa máy chạy nhanh", "Khi luật máy chạy nhanh bắt được, đặt lại thời gian chờ của máy đó về mức đúng (máy nằm trên bản đồ host nên sửa được). Có thể sửa nhầm; hoàn tác ở tab Nhật ký. Cần bật luật máy chạy nhanh.", () => D().ReactFastMachine, v => D().ReactFastMachine = v, danger: true);
        Bool("[Thử nghiệm] Tự trả tình cảm vật nuôi", "Khi luật tình cảm vật nuôi bắt được, đưa tình cảm con vật về mức trước đó. Có thể sửa nhầm; hoàn tác ở tab Nhật ký. Cần bật luật tình cảm vật nuôi.", () => D().ReactAnimalFriendship, v => D().ReactAnimalFriendship = v, danger: true);
        Bool("[Thử nghiệm] Vận may đổi giữa ngày", "Vận may chung của đội đổi giữa ngày (game chỉ đổi lúc sang ngày hay khi cúng ở tượng). Chưa kiểm chứng farmhand ghi được vào trường này, và không biết ai làm. Chỉ ghi nhật ký.", () => D().EnableLuckAlertRule, v => D().EnableLuckAlertRule = v, danger: true);
        Bool("Cho phép luật thử nghiệm cộng điểm và phạt", "Bật thì các luật thử nghiệm trên cũng cộng điểm nghi ngờ và có thể dẫn tới phạt hay hủy ngầm như luật thường. Mặc định TẮT: chỉ ghi nhật ký.", () => D().ExperimentalCountsScore, v => D().ExperimentalCountsScore = v, danger: true);

        // ---------------- Tab "Phản ứng" ----------------
        Section("Hủy tiền gian lận (tính năng chính, bật thủ công)", TabOrder[2]);
        Bool("Bật hủy ngầm", "Host tự lấy lại đúng phần tiền gian lận sau vài chục giây, không báo cho người đó. Mặc định TẮT: có thể hủy nhầm nếu luật bắt nhầm. Chỉ ví riêng.",
            () => D().EnableStealthRevert, v => D().EnableStealthRevert = v, danger: true);
        Choice("Chỉ hủy khi người đó ở mức", "Chỉ hủy khi điểm nghi ngờ của người đó đã tới mức này. Càng cao càng chắc, ít hủy nhầm.",
            () => D().RevertMinLevel.ToString(), v => D().RevertMinLevel = Enum.Parse<ScoreLevel>(v),
            new[] { nameof(ScoreLevel.Medium), nameof(ScoreLevel.High), nameof(ScoreLevel.VeryHigh) }, v => Messages.LevelName(Enum.Parse<ScoreLevel>(v)));
        Section("Thời gian", TabOrder[2]);
        Num("Chờ ít nhất", "Sau khi phát hiện, chờ ít nhất chừng này rồi mới hủy. Bước 1 giây (bấm phải hoặc giữ Shift: bước 10); ví dụ 3 giây. Đặt 0 và 0 để hủy ngay (khi thử).", "giây",
            () => D().RevertDelayMinSeconds, v => D().RevertDelayMinSeconds = (int)v, 0, 600, 1, true);
        Num("Chờ nhiều nhất", "Chờ ngẫu nhiên giữa hai mức để việc hủy không dính với lúc cheat.", "giây",
            () => D().RevertDelayMaxSeconds, v => D().RevertDelayMaxSeconds = (int)v, 0, 1800, 1, true);
        Bool("Hủy cả cây lớn giữa ngày", "Đặt lại giai đoạn lớn của cây bị cheat cho lớn nhanh (host đổi cây trên bản đồ của mình rồi đồng bộ xuống). Chỉ khi quy được cho một người ở mức bên trên và đã bật hủy ngầm. Nếu máy người chơi ghi đè lại thì tự dừng. Mặc định TẮT.",
            () => D().RevertCropGrowth, v => D().RevertCropGrowth = v, danger: true);
        Bool("Lấy lại đồ cheat khỏi rương", "Lấy lại khỏi rương (host sửa được) đồ dính cheat người đó vừa cất, sau trễ ngẫu nhiên; chỉ khi bật hủy ngầm và họ tới mức hủy. Hoàn tác được ở tab Nhật ký. Mặc định BẬT, nhưng chỉ chạy khi Bật hủy ngầm đang bật.", () => D().RevertTaintedChestItems, v => D().RevertTaintedChestItems = v, danger: true);
        Choice("Cách hủy cây", "Đặt lại giai đoạn: cây trở về trước lần cheat. Làm héo: cây vừa bị cheat chết luôn, người cheat mất cả hạt giống và công trồng. Chỉ đụng đúng cây của người đó, không đụng cây khác trên nông trại chung.",
            () => D().CropRevertMode.ToString(), v => D().CropRevertMode = Enum.Parse<CropRevertMode>(v),
            new[] { nameof(CropRevertMode.Reset), nameof(CropRevertMode.Kill) }, v => v == nameof(CropRevertMode.Kill) ? Loc.T("Làm héo cây", "Wither the crop") : Loc.T("Đặt lại giai đoạn", "Reset the stage"));
        Bool("Phạt cây không hủy được", "Mỗi cây cheat mà host không hủy được (đã bị thu hoạch hay đổi trước giờ hủy, để lách) bị cộng vào nợ, trừ dần như khoản vay. Chỉ ví riêng. Mặc định tắt.",
            () => D().FineLostCrops, v => D().FineLostCrops = v, danger: true);
        Num("Tiền phạt mỗi cây", "Số tiền cộng vào nợ cho mỗi cây cheat không hủy được. Mặc định 80g.", "g",
            () => D().LostCropFineGold, v => D().LostCropFineGold = (int)v, 0, 5000, 10, true);
        Section("Gom khoản nhỏ", TabOrder[2]);
        Num("Gom khoản nhỏ trong", "Cheat chia nhỏ (cộng 100g liên tục) được gom lại trong khoảng này, rồi hủy cùng khi người đó tới mức.", "giây",
            () => D().RevertPoolWindowSeconds, v => D().RevertPoolWindowSeconds = (int)v, 60, 3600, 60, true);
        Section("Nợ và thu từ ví (thử nghiệm: máy người chơi có thể ghi đè)", TabOrder[2]);
        Bool("Trừ dần nợ", "Phần gian lận đã bị tiêu mất trước khi hủy thành nợ, trừ dần vào tiền vào sau này. Chỉ ví riêng và không bao giờ làm tiền âm.",
            () => D().EnableRevertDebt, v => D().EnableRevertDebt = v);
        Num("Mỗi khoản tiền vào trừ nợ", "Người đó vẫn giữ phần còn lại của mỗi khoản tiền kiếm được. Mặc định 50: trả một nửa. 100 là trừ hết cho tới khi hết nợ.", "%",
            () => D().RevertDebtPercentOfGain, v => D().RevertDebtPercentOfGain = (int)v, 0, 100, 10, true);
        Num("Luôn chừa trong ví", "Không bao giờ trừ nợ làm ví thấp hơn mức này, để người đó còn mua được hạt giống và thức ăn. Mặc định 300g, đặt 0 để tắt.", "g",
            () => D().RevertDebtKeepMoney, v => D().RevertDebtKeepMoney = (int)v, 0, 10000, 100, true);
        Section("Phạt tiền (thử nghiệm: máy người chơi có thể ghi đè)", TabOrder[2]);
        Bool("Bật phạt tiền", "Host không thể kéo người chơi về hay xóa buff tốc độ. Cách duy nhất là phạt: mỗi lần bị bắt dịch chuyển hoặc chạy nhanh ở mức đủ cao thì cộng một khoản nợ, trừ dần như khoản vay. Chỉ ví riêng. Mặc định TẮT.",
            () => D().EnableMovementFine, v => D().EnableMovementFine = v, danger: true);
        Num("Phạt cheat tốc độ và di chuyển", "Tiền cộng vào nợ mỗi lần bị bắt dịch chuyển, chạy nhanh hay buff tốc độ quá mức. Mặc định 50g, đặt 0 để không phạt loại này. Trừ theo cách thu nợ ở trên.", "g",
            () => D().FineGoldMovement, v => D().FineGoldMovement = (int)v, 0, 20000, 10, true);
        Num("Phạt cây lớn giữa ngày", "Tiền phạt mỗi lần bị bắt cây lớn giữa ngày (cộng thêm phạt riêng mỗi cây không hủy được ở dưới). Mặc định 10g, 0 là không phạt.", "g",
            () => D().FineGoldCrop, v => D().FineGoldCrop = (int)v, 0, 20000, 5, true);
        Num("Mức phạt chung (các luật còn lại)", "Tiền phạt mỗi lần bị bắt với mọi luật chưa có mức riêng (năng lượng, thân thiết, tưới nước, công cụ, nghề, Iridium, máy, túi, vật nuôi, xây nhanh, nâng nhà). Mặc định 0 là không phạt. Muốn mức riêng cho từng luật thì sửa FineGoldEnergy, FineGoldMachine... trong config.json.", "g",
            () => D().FineGoldAll, v => D().FineGoldAll = (int)v, 0, 20000, 10, true);
        Bool("Thu nợ thẳng từ ví", "Mọi khoản nợ (phạt, phần gian lận đã tiêu mất) bị trừ từ phần tiền trong ví vượt mức chừa lại (300g) ngay mỗi lần chụp, kể cả tiền có sẵn, tới khi hết nợ. Tắt thì nợ chạy như khoản vay: chỉ trừ một phần của mỗi khoản tiền vào sau này. Chỉ ví riêng.",
            () => D().FineTakeFromWallet, v => D().FineTakeFromWallet = v);
        Choice("Chỉ phạt khi người đó ở mức", "Chỉ phạt khi điểm nghi ngờ của người đó đã tới mức này, để một lần bắt đơn lẻ (cảnh phim, totem) không bị phạt nhầm.",
            () => D().MovementFineMinLevel.ToString(), v => D().MovementFineMinLevel = Enum.Parse<ScoreLevel>(v),
            new[] { nameof(ScoreLevel.Medium), nameof(ScoreLevel.High), nameof(ScoreLevel.VeryHigh) }, v => Messages.LevelName(Enum.Parse<ScoreLevel>(v)));
        Num("Tối đa lần phạt mỗi ngày", "Số lần phạt tối đa cho mỗi người, mỗi loại vi phạm, trong một ngày game.", "lần",
            () => D().MovementFineMaxPerDay, v => D().MovementFineMaxPerDay = (int)v, 0, 20, 1, true);
        Num("Cách nhau ít nhất", "Hai lần phạt cùng loại cho một người cách nhau tối thiểu chừng này, để một lần hack kéo dài không bị phạt dồn liên tục.", "giây",
            () => D().MovementFineCooldownSeconds, v => D().MovementFineCooldownSeconds = (int)v, 0, 3600, 30, true);
        Section("Phạt lên đồ của người cheat (không đụng người khác)", TabOrder[2]);
        Choice("Áp khi người đó ở mức", "Hình phạt lên đồ chỉ áp khi người đó đang ở mức này trở lên và còn bị bắt. Chỉ đụng máy do họ đặt, cây họ trồng và vật nuôi của họ.",
            () => D().PenaltyMinLevel.ToString(), v => D().PenaltyMinLevel = Enum.Parse<ScoreLevel>(v),
            new[] { nameof(ScoreLevel.Medium), nameof(ScoreLevel.High), nameof(ScoreLevel.VeryHigh) }, v => Messages.LevelName(Enum.Parse<ScoreLevel>(v)));
        Num("Còn hiệu lực sau lần bắt cuối", "Hình phạt còn áp chừng này ngày game sau lần bị bắt gần nhất.", "ngày",
            () => D().PenaltyDays, v => D().PenaltyDays = (int)v, 0, 30, 1, true);
        Bool("Máy chạy chậm hơn", "Máy chế biến do người cheat đặt (game ghi người đặt) mỗi lượt mới mất thêm một phần thời gian. Mặc định tắt.",
            () => D().PenaltySlowMachines, v => D().PenaltySlowMachines = v, danger: true);
        Num("Máy chậm thêm", "Mỗi lượt máy mất thêm chừng này phần trăm thời gian chế biến.", "%",
            () => D().MachineSlowPercent, v => D().MachineSlowPercent = (int)v, 0, 300, 5, true);
        Bool("Cây không lớn một số đêm", "Cây do người cheat trồng đôi khi không lớn qua đêm (như quên tưới). Game không lưu người trồng nên mod tự ghi người đứng gần lúc cây mới trồng; cây không ghi được thì không bị đụng. Mặc định tắt.",
            () => D().PenaltySlowCrops, v => D().PenaltySlowCrops = v, danger: true);
        Num("Cây bỏ lớn mỗi đêm", "Xác suất mỗi cây của họ không lớn trong một đêm.", "%",
            () => D().CropSkipChancePercent, v => D().CropSkipChancePercent = (int)v, 0, 100, 5, true);
        Bool("Vật nuôi kém hơn", "Vật nuôi của người cheat (game ghi chủ) bị trừ tâm trạng và tình cảm mỗi đêm: ít sản phẩm hơn, chất lượng thấp hơn. Mặc định tắt.",
            () => D().PenaltyHurtAnimals, v => D().PenaltyHurtAnimals = v, danger: true);
        Num("Vật nuôi bị trừ mỗi đêm", "Số điểm tâm trạng và tình cảm trừ mỗi đêm cho mỗi con vật của họ.", "điểm",
            () => D().AnimalPenaltyPoints, v => D().AnimalPenaltyPoints = (int)v, 0, 255, 5, true);
        Section("An toàn", TabOrder[2]);
        Num("Điểm tối thiểu của một phát hiện lớn", "Phát hiện nhỏ hơn mức này được gom thay vì hủy ngay; nó cũng quyết định lần hủy nào tính vào hạn mức ngày.", "điểm",
            () => D().RevertMinPoints, v => D().RevertMinPoints = v, 0, 200, 5);
        Num("Tối đa lần hủy mỗi người mỗi ngày", "Chặn hủy hàng loạt nếu có lỗi bắt nhầm. Khoản nhỏ có hạn mức riêng gấp 10 lần.", "lần",
            () => D().RevertMaxPerFarmerPerDay, v => D().RevertMaxPerFarmerPerDay = (int)v, 1, 50, 1, true);
        Num("Số lần bị ghi đè thì ngừng hủy", "Tiền vừa hủy hiện lại ngay (máy người chơi ghi đè) chừng này lần liên tiếp thì ngừng hủy ngầm tiền với người đó tới hết ngày game, chuyển sang ghi nhật ký và phạt.", "lần",
            () => D().RevertOverwriteLimit, v => D().RevertOverwriteLimit = (int)v, 1, 10, 1, true);

        // ---------------- Tab "Nâng cao": ngưỡng và hạn mức, ít khi cần đổi ----------------
        Section("Ngưỡng điểm (người đó thuộc mức nào)", TabOrder[3]);
        Num("Mức Thấp từ", "Điểm nghi ngờ tối thiểu để tính là mức Thấp.", "điểm", () => D().LowThreshold, v => D().LowThreshold = v, 0, 200, 1);
        Num("Mức Trung bình từ", "", "điểm", () => D().MediumThreshold, v => D().MediumThreshold = v, 0, 500, 1);
        Num("Mức Cao từ", "", "điểm", () => D().HighThreshold, v => D().HighThreshold = v, 0, 1000, 1);
        Num("Mức Rất cao từ", "", "điểm", () => D().VeryHighThreshold, v => D().VeryHighThreshold = v, 0, 2000, 5);
        Num("Điểm giảm một nửa sau", "Điểm nghi ngờ giảm dần theo thời gian: sau chừng này thì còn một nửa. 600 giây là 10 phút.", "giây",
            () => D().HalfLifeSeconds, v => D().HalfLifeSeconds = v, 30, 7200, 30);
        Section("Thu thập và địa điểm", TabOrder[3]);
        Bool("Chỉ tha đồ kiếm được ở đúng nơi", "Bật: gỗ, đá, quặng, cá chỉ được tha khi đứng ngoài trời hay trong mỏ (nông sản mọi nơi). Tắt: tha mọi nơi.",
            () => D().GatherAllowanceByLocation, v => D().GatherAllowanceByLocation = v);
        Num("Khoáng sản tính đủ từ giá", "Khoáng sản và đá quý từ giá này trở lên (mỗi món) luôn tính đủ điểm. Kim cương 750g.", "g",
            () => D().MineralFullWeightMinUnitValue, v => D().MineralFullWeightMinUnitValue = v, 0, 2000, 10);
        Num("Tha đồ kiếm được tối đa", "Giá trị đồ kiếm được khi chơi coi là hợp lệ tại một thời điểm.", "g",
            () => D().GatherAllowanceCapacity, v => D().GatherAllowanceCapacity = v, 0, 10000, 100);
        Num("Tha đồ hồi mỗi giây", "Đặt 0 để tắt.", "g", () => D().GatherAllowancePerSecond, v => D().GatherAllowancePerSecond = v, 0, 500, 5);
        Section("Đá quý của Qi", TabOrder[3]);
        Bool("Tha nhặt lẻ chỉ trong mỏ", "Bật: chỉ tha vài viên nhặt lẻ khi đứng trong Mỏ hay Hang Sọ. Tắt: tha mọi nơi.",
            () => D().QiGemLootAllowanceMinesOnly, v => D().QiGemLootAllowanceMinesOnly = v);
        Num("Tha nhặt lẻ tối đa", "Số viên nhặt rơi mà mod không kịp thấy, coi là hợp lệ. Đặt 0 để tắt.", "viên",
            () => D().QiGemLootAllowanceCapacity, v => D().QiGemLootAllowanceCapacity = v, 0, 20, 1);
        Num("Tha nhặt lẻ hồi mỗi giây", "0,05 bằng 1 viên mỗi 20 giây.", "viên",
            () => D().QiGemLootAllowancePerSecond, v => D().QiGemLootAllowancePerSecond = v, 0, 1, 0.01);
        Num("Điểm mỗi viên không rõ nguồn", "Mỗi viên Đá quý Qi tăng mà không giải thích được thì cộng chừng này điểm.", "điểm",
            () => D().QiGemPointsPerGem, v => D().QiGemPointsPerGem = v, 0, 5, 0.1);
        Num("Chờ nguồn hợp lệ", "Đợi nguồn hợp lệ (đơn Qi...) tới trước khi tính điểm, bù độ trễ mạng. 60 tick bằng 1 giây.", "tick",
            () => D().QiGemGraceTicks, v => D().QiGemGraceTicks = (int)v, 60, 1800, 30, true);
        Section("Kỹ năng và di chuyển", TabOrder[3]);
        Num("Kinh nghiệm nhảy tối đa", "Kinh nghiệm tăng hơn mức này giữa hai lần chụp là bất thường.", "điểm KN",
            () => D().SkillXpJumpLimit, v => D().SkillXpJumpLimit = (int)v, 200, 10000, 100, true);
        Num("Tốc độ chạy tối đa", "Chạy thường 5,5; thức ăn tăng tốc tối đa khoảng 9. Vượt mức này nhiều lần liên tiếp thì bị tính. Đo theo đồng hồ thật nên host giật lag không gây báo nhầm.", "pixel/tick",
            () => D().MaxSpeedPxPerTick, v => D().MaxSpeedPxPerTick = v, 6, 40, 1);
        Num("Buff tốc độ hợp lệ tối đa", "Tổng buff tốc độ của người chơi vượt mức này (hai lần chụp liên tiếp) thì bị tính. Thức ăn và đồ uống cộng lại khoảng 4, menu cheat đặt tới 10.", "",
            () => D().BuffSpeedMax, v => D().BuffSpeedMax = v, 1, 20, 0.5);
        Num("Tốc độ cưỡi ngựa tối đa", "Cưỡi ngựa thường khoảng 10,6, có buff tối đa khoảng 15.", "pixel/tick",
            () => D().MaxMountedSpeedPxPerTick, v => D().MaxMountedSpeedPxPerTick = v, 10, 60, 1);
        Section("Năng lượng, thân thiết NPC, cây", TabOrder[3]);
        Num("Năng lượng đầy liên tiếp", "Số lần chụp liên tiếp đang dùng công cụ mà năng lượng vẫn đầy thì mới tính. Dùng bình thường chỉ có 1 đến 2 lần trước khi năng lượng tụt.", "lần",
            () => D().EnergyStreak, v => D().EnergyStreak = (int)v, 2, 30, 1, true);
        Num("Thân thiết tăng vọt một NPC", "Điểm thân thiết với một NPC tăng nhiều hơn mức này giữa hai lần chụp là bất thường. 250 điểm một tim; quà sinh nhật được yêu thích tối đa khoảng 960.", "điểm",
            () => D().FriendshipJumpMax, v => D().FriendshipJumpMax = (int)v, 250, 5000, 50, true);
        Num("Thân thiết tối đa một ngày", "Tổng điểm tăng với một NPC trong một ngày game vượt mức này là bất thường.", "điểm",
            () => D().FriendshipDayMax, v => D().FriendshipDayMax = (int)v, 500, 10000, 100, true);
        Num("Điểm mỗi lần cây lớn bất thường", "Điểm cộng cho người đứng một mình ở địa điểm có cây lớn giữa ngày.", "điểm",
            () => D().CropGrowthPoints, v => D().CropGrowthPoints = v, 0, 50, 1);
        Num("Tưới tự nhiên: số ô tối thiểu", "Số ô đất đổi sang đã tưới trong một lần chụp mà không ai cầm bình tưới thì bất thường.", "ô",
            () => D().AutoWaterMinTiles, v => D().AutoWaterMinTiles = (int)v, 1, 100, 1, true);
        Num("Tưới có bình: số ô tối đa", "Dù có người cầm bình tưới, một lần chụp hơn chừng này ô được tưới cũng bất thường.", "ô",
            () => D().AutoWaterMaxWithCan, v => D().AutoWaterMaxWithCan = (int)v, 1, 300, 5, true);
        Num("Iridium tăng nhanh từ", "Số món chất lượng Iridium tăng trong một lần chụp (cộng đồ không rõ nguồn) thì tính.", "món",
            () => D().IridiumBurst, v => D().IridiumBurst = (int)v, 1, 200, 1, true);
        // Tính năng thử nghiệm: bật lên có thể bắt nhầm hoặc trừ nhầm tiền người chơi, nên menu hỏi lại trước khi bật.
        const string MoneyRisk = "Tính năng thử nghiệm: có thể bắt nhầm hoặc trừ nhầm tiền người chơi. Bấm lần nữa để bật.";
        const string ThingRisk = "Tính năng thử nghiệm: có thể bắt nhầm hoặc phạt nhầm đồ của người chơi. Bấm lần nữa để bật.";
        var moneyLabels = new HashSet<string> { "Bật phạt tiền", "Thu nợ thẳng từ ví", "Trừ dần nợ", "Phạt cây không hủy được" };
        var thingLabels = new HashSet<string> { "Máy chạy chậm hơn", "Cây không lớn một số đêm", "Vật nuôi kém hơn", "Cho phép luật thử nghiệm cộng điểm và phạt" };
        foreach (var o in l)
        {
            if (o.Kind != OptionKind.Bool) continue;
            if (moneyLabels.Contains(o.Label)) o.RiskText = MoneyRisk;
            else if (thingLabels.Contains(o.Label) || o.Label.StartsWith("[Thử nghiệm]")) o.RiskText = ThingRisk;
        }
        return l;
    }

    /// <summary>Đổi số theo bước, giữ trong khoảng cho phép và làm tròn để tránh sai số (0,1 + 0,1 + 0,1).</summary>
    public static double Nudge(OptionDef d, double current, int direction, bool big) =>
        MenuHelpers.Nudge(current, direction, d.Step, d.Min, d.Max, big);

    public static string NextChoice(OptionDef d, string current, int direction) =>
        d.Choices.Length == 0 ? current : d.Choices[MenuHelpers.NextIndex(d.Choices.Length, Array.IndexOf(d.Choices, current), direction)];
}
