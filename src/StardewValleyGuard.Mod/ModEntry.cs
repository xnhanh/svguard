using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>Lớp nối SMAPI: chụp trạng thái, đẩy vào Core, phản ứng với kết quả. Chỉ chạy trên máy host.</summary>
internal sealed partial class ModEntry : StardewModdingAPI.Mod
{
    private ModConfig _config = new();
    private GuardEngine _engine = null!;
    private WorldPenalties _penalties = null!;
    private readonly ChestWatcher _chestWatcher = new();
    private readonly List<(long farmer, string name, string loc, int x, int y, string item, int count, long due)> _chestReverts = new();
    private readonly EventFeed _feed = new();

    /// <summary>Thêm một dòng vào nhật ký sự kiện trong game (menu ~, tab Nhật ký). Log đầy đủ vẫn ghi ra file.</summary>
    private void Note(EventSeverity sev, string category, long farmerId, string name, string text, string? mergeKey = null, string? undoKind = null, string? undoData = null)
    {
        try { _feed.Add(sev, category, farmerId, name, text, (int)Game1.stats.DaysPlayed, Game1.timeOfDay, mergeKey, undoKind, undoData); } catch { }
    }
    private long _lastMachinePass;
    private string _logDir = "";
    private bool _notedNotHost;
    private readonly QiGemSources _qiGems = new();
    private readonly PlayerSourceWatcher _sources = new();
    private RevertStore _revertStore = null!;
    private EventStore _eventStore = null!;
    private long _feedSavedVersion = -1, _lastFeedSaveTick;
    private int _lastRevertVersion;
    private ConfigMenu _menu = null!;
    private (bool money, bool item, bool qi) _ruleFlags;

    public override void Entry(IModHelper helper)
    {
        _config = helper.ReadConfig<ModConfig>();
        MenuTexts.Apply(_config.Language);
        helper.WriteConfig(_config); // ghi lại để file config.json luôn có đủ mọi tùy chọn
        _logDir = Path.Combine(helper.DirectoryPath, "logs");
        _config.Detection.Normalize();
        _engine = NewEngine();
        _penalties = new WorldPenalties(() => _config.Detection, () => _engine, WriteLog, (id, text, undoKind, undoData) => Note(EventSeverity.Action, EventCategory.Action, id, id == 0 ? "" : (Game1.getFarmer(id)?.Name ?? ""), text, null, undoKind.Length > 0 ? undoKind : null, undoData.Length > 0 ? undoData : null));
        _menu = new ConfigMenu(helper, ModManifest, () => _config, OnMenuSaved);
        _revertStore = new RevertStore(helper, Monitor);
        _eventStore = new EventStore(helper, Monitor);
        helper.Events.GameLoop.GameLaunched += (_, _) => ConnectMenu();

        helper.Events.GameLoop.SaveLoaded += (_, _) => { _engine = NewEngine(); _notedNotHost = false; _qiGems.Reset(); _sources.Reset(); LoadPendingReverts(); LoadFeed(); };
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => { SaveFeed(force: true); _engine = NewEngine(); _qiGems.Reset(); _sources.Reset(); };
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.Input.ButtonPressed += OnButtonPressed;
        helper.Events.Multiplayer.PeerConnected += OnPeerConnected;
        helper.Events.GameLoop.DayEnding += OnDayEnding;
        helper.Events.GameLoop.DayStarted += (_, _) => { _dayTransition = false; _engine.NotifyDayTransition(); if (Context.IsMainPlayer) { _engine.NotifyDayStarted(Game1.ticks); _penalties.AfterNewDay(); } };
        helper.Events.Multiplayer.PeerDisconnected += (_, e) => { _chestWatcher.Forget(e.Peer.PlayerID); _engine.Forget(e.Peer.PlayerID); _health.Forget(e.Peer.PlayerID); _peers.Remove(e.Peer.PlayerID); _sources.Forget(e.Peer.PlayerID); };

        helper.ConsoleCommands.Add("svguard", "Stardew Valley Guard. Gõ 'svguard help' để xem lệnh.", OnCommand);

        Monitor.Log(Loc.T($"Stardew Valley Guard đã tải. Chế độ cảnh báo: {_config.Mode} (chỉ báo và ghi log; không liên quan tới phản ứng). {ReactionSummary()}. Chỉ hoạt động trên máy host.", $"Stardew Valley Guard loaded. Alert mode: {_config.Mode} (report and log only; unrelated to reactions). {ReactionSummary()}. Only active on the host machine."), LogLevel.Info);
        WarnExperimentalOn();
    }

    private GuardEngine NewEngine()
    {
        var o = _config.Detection;
        _ruleFlags = (o.EnableMoneyCreationRule, o.EnableItemCreationRule, o.EnableQiGemRule);
        return new GuardEngine(o);
    }

    // ---------------- Menu cài đặt: menu tự vẽ (phím ` hoặc ~) và Generic Mod Config Menu (tùy chọn) ----------------

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady) return;
        bool menuKey = e.Button == _config.MenuKey && _config.RegisterConfigMenu;
        bool boardKey = e.Button == _config.ScoreboardKey;
        if (!menuKey && !boardKey) return;
        if (Game1.activeClickableMenu is GuardMenu or ScoreboardMenu) return; // đang mở: chính menu tự xử lý phím để đóng
        if (Game1.keyboardDispatcher?.Subscriber != null) return; // đang gõ chữ (khung chat...): không cướp phím
        if (!Context.IsPlayerFree) return;
        Helper.Input.Suppress(e.Button);
        if (boardKey) OpenScoreboard(); else OpenMenu();
    }

    private void OpenMenu(bool openLog = false)
    {
        if (!Context.IsWorldReady)
        {
            Monitor.Log(Loc.T("Hãy vào ván chơi rồi mở menu (phím ` hoặc ~ hoặc lệnh 'svguard menu').", "Enter a game first, then open the menu (key ` or ~, or the command 'svguard menu')."), LogLevel.Info);
            return;
        }
        Game1.activeClickableMenu = new GuardMenu(_config, Context.IsMainPlayer, draft =>
        {
            _config.CopyFrom(draft);
            OnMenuSaved();
        }, OpenScoreboard, feed: _feed, openLog: openLog, onUndo: UndoEvent);
    }

    private void ConnectMenu()
    {
        if (!_menu.TryConnect())
        {
            Monitor.Log($"Menu cài đặt của mod mở bằng phím {_config.MenuKey} (` hoặc ~). Không có Generic Mod Config Menu nên bỏ qua phần tích hợp GMCM.", LogLevel.Trace);
            return;
        }
        if (_config.RegisterConfigMenu) _menu.Register();
    }

    /// <summary>Gọi khi người chơi bấm Lưu trong menu: chuẩn hóa giá trị, ghi config.json, dựng lại engine nếu đổi luật bật/tắt.</summary>
    private void OnMenuSaved()
    {
        MenuTexts.Apply(_config.Language);
        bool fixedValues = _config.Detection.Normalize();
        Helper.WriteConfig(_config);
        var o = _config.Detection;
        if (_ruleFlags != (o.EnableMoneyCreationRule, o.EnableItemCreationRule, o.EnableQiGemRule))
        {
            _engine = NewEngine(); // luật bật/tắt được nạp lúc dựng engine; điểm và sổ cái của ván đang chơi bắt đầu lại
            ApplyAllowedModsToAll();
            Monitor.Log(Loc.T("Đã đổi luật bật/tắt: sổ cái và điểm đã được làm mới.", "Rules were turned on or off: the ledger and scores were refreshed."), LogLevel.Info);
        }
        ApplyAllowedModsToAll();   // bật tắt danh sách mod được phép có hiệu lực ngay
        WarnExperimentalOn();
        Monitor.Log(Loc.T("Đã lưu cài đặt Stardew Valley Guard", "Saved Stardew Valley Guard settings") + (fixedValues ? Loc.T(" (một số giá trị vô lý đã được sửa)", " (some nonsensical values were corrected)") : "") + ".", LogLevel.Info);
        if (Context.IsWorldReady && !Context.IsMainPlayer)
            Monitor.Log(Loc.T("Bạn không phải host của ván này nên cài đặt chỉ được lưu, không có tác dụng ở ván này.", "You are not the host of this game, so the settings are only saved and have no effect in this game."), LogLevel.Info);
    }

    private void CmdMenu(string arg)
    {
        string a = arg.Trim().ToLowerInvariant();
        if (a is "" or "open") { OpenMenu(); return; }
        if (a == "check") { CmdMenuCheck(); return; }
        if (a == "log") { OpenMenu(openLog: true); return; }
        if (a is "on" or "off")
        {
            _config.RegisterConfigMenu = a == "on";
            Helper.WriteConfig(_config);
            if (a == "on")
            {
                if (_menu.Available) _menu.Register();
                Monitor.Log($"Đã bật menu cài đặt: mở bằng phím {_config.MenuKey} (` hoặc ~) trong ván" + (_menu.Registered ? ", và trong Generic Mod Config Menu." : "."), LogLevel.Info);
            }
            else
            {
                _menu.Unregister();
                Monitor.Log("Đã tắt menu cài đặt (phím và Generic Mod Config Menu). Lệnh 'svguard menu open' vẫn mở được menu.", LogLevel.Info);
            }
            return;
        }
        Monitor.Log(
            $"Menu cài đặt: {(_config.RegisterConfigMenu ? "bật" : "tắt")}; phím mở: {_config.MenuKey}; " +
            $"Generic Mod Config Menu: {(_menu.Available ? (_menu.Registered ? "đã đăng ký" : "đã cài, chưa đăng ký") : "chưa cài (không bắt buộc)")}. " +
            "Dùng 'svguard menu open', 'svguard menu on' hoặc 'svguard menu off'.", LogLevel.Info);
    }

    /// <summary>Đo toàn bộ chữ của menu bằng font game ở nhiều kích thước cửa sổ, báo chỗ tràn và ký tự font không vẽ được.</summary>
    private void CmdMenuCheck()
    {
        if (!Context.IsWorldReady && Game1.uiViewport.Width <= 0) { Monitor.Log(Loc.T("Chưa có cửa sổ game để đo.", "There is no game window to measure yet."), LogLevel.Warn); return; }
        var menu = new GuardMenu(_config, true, _ => { }, () => { }, silent: true);
        var problems = menu.Audit();
        if (problems.Count == 0) { Monitor.Log("Kiểm tra bố cục menu: không thấy chữ tràn hay ký tự lỗi ở các cỡ cửa sổ 1920x1080, 1280x720, 1024x600, 853x480, 800x600.", LogLevel.Info); return; }
        Monitor.Log(Loc.T($"Kiểm tra bố cục menu: {problems.Count} vấn đề", $"Menu layout check: {problems.Count} problems"), LogLevel.Warn);
        foreach (var p in problems) Monitor.Log("  " + p, LogLevel.Warn);
    }

    // ---------------- Hủy ngầm: thực hiện, ghi log, lệnh kiểm tra ----------------

    /// <summary>Mở ván: nhập hàng chờ hủy ngầm đã ghi lần trước (chỉ host, chỉ file của đúng ván này, chỉ khi còn mới trong 24 giờ).</summary>
    private void LoadPendingReverts()
    {
        _lastRevertVersion = 0;
        if (!Context.IsMainPlayer) return;   // luôn nhập (kể cả khi hủy ngầm đang tắt) để lần ghi sau không làm mất nợ và hạn phạt; việc hủy chỉ chạy khi bật hủy ngầm
        int n = _revertStore.Load(_engine, Constants.SaveFolderName ?? "", Game1.ticks, TimeSpan.FromHours(24));
        _lastRevertVersion = _engine.RevertQueueVersion;
        _lastRevertCount = _engine.PendingReverts;
        if (n > 0) Monitor.Log($"[huy-ngam] Đã nhập {n} việc hủy đang chờ từ lần chơi trước.", LogLevel.Debug);
        if (n > 0) WriteLog($"REVERT-LOADED count={n} debts={_engine.Debts.Count} pool={_engine.ExportPool(Game1.ticks).Count}");
    }

    /// <summary>Mở ván: nạp nhật ký sự kiện đã ghi lần trước (chỉ host, chỉ file của đúng ván này).</summary>
    private void LoadFeed()
    {
        _feed.Clear();
        _feedSavedVersion = _feed.Version;
        if (!Context.IsMainPlayer) return;
        int n = _eventStore.Load(_feed, Constants.SaveFolderName ?? "");
        _feedSavedVersion = _feed.Version;
        if (n > 0) Monitor.Log(Loc.T($"Đã nạp {n} dòng nhật ký sự kiện từ lần chơi trước (xem: svguard menu log).", $"Loaded {n} event log rows from the previous session (see: svguard menu log)."), LogLevel.Debug);
    }

    /// <summary>Ghi nhật ký khi có dòng mới (tối đa 5 giây một lần), hoặc ngay khi <paramref name="force"/>. Chỉ host.</summary>
    private void SaveFeed(bool force = false)
    {
        if (!Context.IsMainPlayer || !Context.IsWorldReady) return;
        if (_feed.Version == _feedSavedVersion) return;
        if (!force && Game1.ticks - _lastFeedSaveTick < 300) return;
        _feedSavedVersion = _feed.Version;
        _lastFeedSaveTick = Game1.ticks;
        _eventStore.Save(_feed, Constants.SaveFolderName ?? "");
    }

    private int _lastRevertCount, _lastDebtCount;
    private long _lastRevertSaveTick;

    private void SavePendingRevertsIfChanged()
    {
        if (_engine.RevertQueueVersion == _lastRevertVersion) return;
        // Thêm, gộp, xóa việc: ghi ngay. Thay đổi nhỏ (hoãn do người offline, ví gom thêm khoản, trừ nợ) ghi tối đa 5 giây một lần.
        bool structural = _engine.PendingReverts != _lastRevertCount || _engine.Debts.Count != _lastDebtCount;
        if (!structural && Game1.ticks - _lastRevertSaveTick < 300) return;
        _lastRevertVersion = _engine.RevertQueueVersion;
        _lastRevertCount = _engine.PendingReverts;
        _lastRevertSaveTick = Game1.ticks;
        _lastDebtCount = _engine.Debts.Count;
        _revertStore.Save(_engine, Constants.SaveFolderName ?? "", Game1.ticks);
    }


    private void RunReverts(IEnumerable<PlannedRevert> due, List<Farmer> farmers, long tick)
    {
        foreach (var plan in due)
        {
            var target = farmers.FirstOrDefault(x => x.UniqueMultiplayerID == plan.FarmerId);
            if (target == null)
            {
                _engine.DeferRevert(plan, tick); // người này đang offline: giữ việc hủy, thử lại khi họ vào lại
                continue;
            }
            if (IsTrusted(target))
            {
                WriteLog($"REVERT-SKIP farmer={plan.FarmerId} rule={plan.RuleId} {plan.Action.Describe()} (người này được tin tưởng)");
                continue;
            }
            if (!StealthReverter.CanApply(plan, out var why))
            {
                WriteLog($"REVERT-SKIP farmer={plan.FarmerId} rule={plan.RuleId} {plan.Action.Describe()} ({why})");
                continue;
            }
            int moneyBefore = target.Money;
            var applied = StealthReverter.Apply(plan, target);
            int debtAdded = _engine.ReportRevertOutcome(plan, applied?.Amount ?? 0, tick); // phần chưa lấy lại được (tiêu mất rồi) thành nợ
            if (debtAdded > 0)
                LogDebt("DEBT-CREATED", target.UniqueMultiplayerID, target.Name, debtAdded, $"phần gian lận {plan.Action.Amount}g, lấy lại được {plan.Action.Amount - debtAdded}g, còn lại thành nợ");
            if (applied == null)
            {
                WriteLog($"REVERT-SKIP farmer={plan.FarmerId} rule={plan.RuleId} {plan.Action.Describe()} (người chơi không còn đủ tiền để hủy)");
                continue;
            }
            Monitor.Log($"[huy-ngam] Đã hủy {applied.Describe()} của {target.Name} (luật {plan.RuleId})", LogLevel.Debug);
            WriteLog($"REVERT farmer={target.UniqueMultiplayerID} rule={plan.RuleId} {applied.Describe()} số dư {moneyBefore}g -> {target.Money}g");
            Note(EventSeverity.Action, EventCategory.Action, target.UniqueMultiplayerID, target.Name, EventText.MoneyReverted(target.Name, applied.Describe()), null,
                applied.Kind == RevertKind.Money ? UndoKinds.Money : null, applied.Kind == RevertKind.Money ? UndoPayload.Encode(("farmer", target.UniqueMultiplayerID), ("amount", applied.Amount)) : null);
        }
    }

    private void LogDebt(string tag, long farmerId, string name, int amount, string note)
    {
        int total = _engine.GetDebt(farmerId);
        string line = $"{tag} farmer={farmerId} name={name} {amount}g (nợ còn {total}g) {note}";
        WriteLog(line);
        Monitor.Log("[huy-ngam] " + line, LogLevel.Debug);
        string text = tag switch
        {
            "DEBT-FINE" => EventText.Fine(name, amount, total, note.Replace("phạt: ", "")),
            "DEBT-CREATED" => Loc.T($"{name} đã tiêu hết tiền gian lận trước khi bị hủy: {amount:N0}g thành nợ (nợ còn {total:N0}g)", $"{name} spent the cheated money before it was reverted: {amount:N0}g became debt (debt left {total:N0}g)"),
            "DEBT-PAID" => EventText.DebtPaid(name, amount, total),
            "DEBT-CLEARED" => EventText.DebtPaid(name, amount, 0),
            "DEBT-INTEREST" => Loc.T($"Lãi nợ của {name}: +{amount:N0}g (nợ còn {total:N0}g)", $"Interest on {name}'s debt: +{amount:N0}g (debt left {total:N0}g)"),
            _ => Loc.T($"{name}: {tag} {amount:N0}g (nợ còn {total:N0}g)", $"{name}: {tag} {amount:N0}g (debt left {total:N0}g)"),
        };
        string? uk = tag switch { "DEBT-FINE" or "DEBT-INTEREST" or "DEBT-CREATED" => UndoKinds.Debt, "DEBT-PAID" or "DEBT-CLEARED" => UndoKinds.Refund, _ => null };
        int undoAmount = tag == "DEBT-CREATED" ? amount + _engine.LastDebtPenalty : amount;
        Note(EventSeverity.Action, EventCategory.Action, farmerId, name, text, null, uk, uk == null ? null : UndoPayload.Encode(("farmer", farmerId), ("amount", undoAmount)));
    }

    /// <summary>Trừ dần nợ: khi người có nợ nhận thêm tiền, trừ vào khoản đó. Chỉ ví riêng, không làm tiền âm.</summary>
    private void RunDebtPayments(List<Farmer> farmers, long tick)
    {
        foreach (var pay in _engine.TakeDebtPayments())
        {
            var target = farmers.FirstOrDefault(x => x.UniqueMultiplayerID == pay.FarmerId);
            if (target == null || IsTrusted(target)) continue;
            if (!Game1.player.team.useSeparateWallets.Value) continue; // ví chung: không bao giờ trừ tiền
            int take = Math.Min(Math.Min(pay.Amount, _engine.GetDebt(pay.FarmerId)), target.Money - pay.Keep);   // không vượt nợ còn lại, luôn chừa mức tiền tối thiểu
            if (take <= 0) continue;
            Game1.player.team.AddIndividualMoney(target, -take);
            int left = _engine.ReportDebtPaid(target.UniqueMultiplayerID, take, tick);
            LogDebt(left == 0 ? "DEBT-CLEARED" : "DEBT-PAID", target.UniqueMultiplayerID, target.Name, take, left == 0 ? "đã trả hết nợ" : "trả nợ (đã chừa lại ví tối thiểu)");
        }
    }

    /// <summary>
    /// Hủy ngầm cây lớn giữa ngày (tùy chọn RevertCropGrowth): đặt lại giai đoạn lớn của cây trên bản đồ host. Chỉ đổi khi cây vẫn đang lớn hơn mốc đã lưu
    /// và cùng loại cây. Host đổi trường mạng của bản đồ nên thay đổi được đồng bộ xuống máy người chơi; nếu máy họ ghi đè lại thì engine tự dừng hủy.
    /// </summary>
    private void RunCropReverts(long tick)
    {
        foreach (var ap in _engine.TakeApprovedCropReverts())
        {
            Note(EventSeverity.Action, EventCategory.Action, ap.FarmerId, ap.FarmerName, EventText.CropRevertPlanned(ap.FarmerName, ap.Crops.Count, Math.Max(0, (ap.DueTick - tick) / 60.0)));
            string pl = $"CROP-REVERT-PLAN farmer={ap.FarmerId} name={ap.FarmerName} location={ap.Location} cây={ap.Crops.Count} sẽ đặt lại sau khoảng {Math.Max(0, (ap.DueTick - tick) / 60.0):0} giây";
            WriteLog(pl);
            Monitor.Log("[huy-ngam] " + pl, LogLevel.Debug);
        }
        foreach (var plan in _engine.TakeDueCropReverts(tick, (int)Game1.stats.DaysPlayed))
        {
            var loc = Game1.getLocationFromName(plan.Location);
            if (loc == null) continue;
            var applied = new List<CropRevertItem>();
            var lost = new List<CropRevertItem>();
            var undoItems = new List<string>();   // trạng thái cây trước khi hủy: dùng để hoàn tác
            bool kill = plan.Kill || _config.Detection.CropRevertMode == CropRevertMode.Kill;
            foreach (var c in plan.Crops)
            {
                var tile = new Microsoft.Xna.Framework.Vector2(c.X, c.Y);
                StardewValley.TerrainFeatures.HoeDirt? dirt = loc.terrainFeatures.TryGetValue(tile, out var tf) ? tf as StardewValley.TerrainFeatures.HoeDirt : null;
                if (dirt == null && loc.Objects.TryGetValue(tile, out var obj) && obj is StardewValley.Objects.IndoorPot pot) dirt = pot.hoeDirt.Value;
                var crop = dirt?.crop;
                // Cây đã biến mất hoặc đổi loại (thu hoạch, nhổ, trồng lại) trước giờ hủy: không hủy được (có thể bị phạt theo tùy chọn FineLostCrops).
                if (crop == null || crop.indexOfHarvest.Value != c.SeedId) { lost.Add(c); continue; }
                if (crop.dead.Value) continue;   // đã bị làm héo từ kế hoạch khác
                bool stillAhead = crop.currentPhase.Value > c.Phase || (crop.currentPhase.Value == c.Phase && crop.dayOfCurrentPhase.Value > c.DayOfPhase);
                if (!stillAhead) continue;       // đã được đặt lại từ kế hoạch khác
                undoItems.Add($"{c.X}~{c.Y}~{c.SeedId}~{crop.currentPhase.Value}~{crop.dayOfCurrentPhase.Value}~{(crop.fullyGrown.Value ? 1 : 0)}");
                if (kill)
                {
                    crop.Kill();                 // chỉ đúng cây của kế hoạch này (cây vừa bị cheat), không đụng cây khác
                }
                else
                {
                    crop.currentPhase.Value = c.Phase;
                    crop.dayOfCurrentPhase.Value = c.DayOfPhase;
                    crop.fullyGrown.Value = c.FullyGrown;
                    crop.updateDrawMath(tile);
                }
                applied.Add(c);
            }
            _engine.ReportCropReverted(plan, applied, lost, tick);
            Note(EventSeverity.Action, EventCategory.Action, plan.FarmerId, plan.FarmerName, EventText.CropReverted(plan.FarmerName, applied.Count, plan.Crops.Count, lost.Count, kill, kill && plan.Kill && _config.Detection.CropRevertMode != CropRevertMode.Kill), null, undoItems.Count > 0 ? UndoKinds.Crop : null, undoItems.Count > 0 ? UndoPayload.Encode(("farmer", plan.FarmerId), ("loc", plan.Location), ("items", string.Join(";", undoItems))) : null);
            string line = $"CROP-REVERT farmer={plan.FarmerId} name={plan.FarmerName} location={plan.Location} cách={(kill ? (plan.Kill && _config.Detection.CropRevertMode != CropRevertMode.Kill ? "làm héo (bị ghi đè nên chuyển sang)" : "làm héo") : "đặt lại giai đoạn")} cây={applied.Count}/{plan.Crops.Count}" + (lost.Count > 0 ? $" không hủy được {lost.Count} (đã thu hoạch hoặc đổi)" : "");
            WriteLog(line);
            Monitor.Log("[huy-ngam] " + line, LogLevel.Debug);
        }
    }

    private void LogRevertPlan(PlannedRevert plan, long tick)
    {
        double secs = Math.Max(0, (plan.DueTick - tick) / 60.0);
        Note(EventSeverity.Action, EventCategory.Action, plan.FarmerId, plan.FarmerName, EventText.RevertPlanned(plan.FarmerName, plan.Action.Describe(), secs));
        string line = $"REVERT-PLAN farmer={plan.FarmerId} name={plan.FarmerName} rule={plan.RuleId} {plan.Action.Describe()} sẽ hủy sau khoảng {secs:0} giây";
        WriteLog(line);
        Monitor.Log("[huy-ngam] " + line, LogLevel.Debug);
    }

    private void CmdRevert(string arg)
    {
        if (!RequireHost()) return;
        string a = arg.Trim().ToLowerInvariant();
        if (a.StartsWith("forgive"))
        {
            var who = Find(a.Length > 7 ? a.Substring(7).Trim() : "");
            if (who == null) { Monitor.Log(Loc.T("Cú pháp: svguard revert forgive <tên|id>", "Usage: svguard revert forgive <name|id>"), LogLevel.Warn); return; }
            int had = _engine.ForgiveDebt(who.UniqueMultiplayerID);
            WriteLog($"DEBT-FORGIVEN farmer={who.UniqueMultiplayerID} name={who.Name} {had}g (host tha)");
            Monitor.Log(Loc.T($"Đã tha nợ {had}g của {who.Name}.", $"Forgave {had}g of {who.Name}'s debt."), LogLevel.Info);
            return;
        }
        var pending = _engine.PendingRevertList;
        if (a == "now")
        {
            var farmers = Game1.getOnlineFarmers().Where(IsObserved).ToList();
            var all = _engine.TakeAllReverts();
            RunReverts(all, farmers, Game1.ticks);
            Monitor.Log(Loc.T($"Đã thực hiện ngay {all.Count} việc hủy đang chờ (xem logs để biết việc nào thật sự hủy được).", $"Ran {all.Count} pending reverts right away (see the logs to find out which ones actually reverted)."), LogLevel.Info);
            return;
        }
        Monitor.Log($"Hủy ngầm: {(_config.Detection.EnableStealthRevert ? "bật" : "tắt")}, loại được hủy: {string.Join(", ", _config.Detection.RevertKinds)}, " +
                    $"trễ {_config.Detection.RevertDelayMinSeconds} tới {_config.Detection.RevertDelayMaxSeconds} giây, đang chờ: {pending.Count}.", LogLevel.Info);
        foreach (var p in pending)
            Monitor.Log($"  - {p.FarmerName}: {p.Action.Describe()} (luật {p.RuleId}), còn khoảng {Math.Max(0, (p.DueTick - Game1.ticks) / 60.0):0} giây", LogLevel.Info);
        if (!Game1.player.team.useSeparateWallets.Value) Monitor.Log("Ván đang dùng ví chung: hủy ngầm tiền tạm dừng (trừ tiền là cả đội mất). Mod vẫn cảnh báo và tính điểm; kick là việc của host.", LogLevel.Info);
        foreach (var kv in _engine.Debts) Monitor.Log($"  - Nợ: {Game1.getFarmer(kv.Key)?.Name ?? kv.Key.ToString()} còn nợ {kv.Value}g, trừ {_config.Detection.RevertDebtPercentOfGain}% mỗi khoản tiền vào và luôn chừa {_config.Detection.RevertDebtKeepMoney}g trong ví (svguard revert forgive <tên|id> để tha).", LogLevel.Info);
        Monitor.Log("Dùng 'svguard revert now' để thực hiện ngay mọi việc đang chờ (khi thử). Đặt RevertDelayMinSeconds và RevertDelayMaxSeconds về 0 để hủy ngay sau khi phát hiện.", LogLevel.Info);
    }

    // ---------------- Bảng điểm trên màn hình và danh sách mod của người chơi ----------------

    // ---------------- Mod được phép ----------------

    /// <summary>
    /// Đặt các luật bỏ qua cho một người theo danh sách mod họ cài (đọc qua SMAPI) và danh sách mod được phép của host. Người có công cụ cheat trong danh sách mod
    /// không được miễn luật nào. Mã mod do máy người chơi tự báo nên cheat có thể giả mạo; đây chỉ là cách tránh bắt nhầm, không phải bảo mật.
    /// </summary>
    private void ApplyAllowedMods(PeerInfo info)
    {
        var o = _config.Detection;
        if (!o.EnableAllowedMods || !info.HasSmapi) { _engine.SetExemptRules(info.Id, Array.Empty<string>()); return; }
        var rules = RuleGroups.ExemptRulesFor(info.Mods.Select(m => m.Id ?? ""), o.AllowedMods, info.Suspect.Count > 0);
        _engine.SetExemptRules(info.Id, rules);
        string name = Game1.getFarmer(info.Id)?.Name ?? info.Id.ToString();
        if (rules.Count > 0)
        {
            var used = o.AllowedMods.Keys.Where(k => info.Mods.Any(m => string.Equals(m.Id, k, StringComparison.OrdinalIgnoreCase))).ToList();
            WriteLog($"ALLOW-MODS farmer={info.Id} name={name} mod={string.Join('|', used)} bỏ qua luật: {string.Join(',', rules.OrderBy(r => r))}");
            Note(EventSeverity.Info, EventCategory.System, info.Id, name, Loc.T($"{name} cài {string.Join(", ", used)}: mod được phép, bỏ qua luật {string.Join(", ", rules.OrderBy(r => r))}", $"{name} has {string.Join(", ", used)}: allowed mod, rules skipped: {string.Join(", ", rules.OrderBy(r => r))}"));
            Monitor.Log($"[mod-duoc-phep] {name} cài {string.Join(", ", used)}: bỏ qua luật {string.Join(", ", rules.OrderBy(r => r))}", LogLevel.Info);
        }
        else if (info.Suspect.Count > 0 && o.AllowedMods.Keys.Any(k => info.Mods.Any(m => string.Equals(m.Id, k, StringComparison.OrdinalIgnoreCase))))
            { WriteLog($"ALLOW-MODS-DENIED farmer={info.Id} name={name} có mod cheat trong danh sách nên không được miễn luật nào"); Note(EventSeverity.Notice, EventCategory.System, info.Id, name, $"{name} có mod cheat trong danh sách mod nên không được miễn luật nào"); }
    }

    private void ApplyAllowedModsToAll()
    {
        foreach (var p in _peers.Values) ApplyAllowedMods(p);
    }

    /// <summary>In các sự kiện gần nhất ra console SMAPI (nhật ký đầy đủ hơn xem trong game: svguard menu log).</summary>
    private void CmdLog(string arg)
    {
        int n = int.TryParse(arg.Trim(), out var k) ? Math.Clamp(k, 1, 100) : 20;
        var list = _feed.Query().Take(n).Reverse().ToList();
        if (list.Count == 0) { Monitor.Log(Loc.T("Chưa có sự kiện nào trong nhật ký (nhật ký chỉ lưu từ lúc mở game; log đầy đủ nằm trong thư mục logs của mod).", "No events in the log yet (the log is only kept since the game was opened; the full log is in the mod's logs folder)."), LogLevel.Info); return; }
        foreach (var e in list) Monitor.Log($"{e.RealTime:HH:mm:ss} [{e.GameTimeText}] {e.Text}" + (e.Count > 1 ? $" (x{e.Count})" : ""), LogLevel.Info);
        Monitor.Log(Loc.T("Xem trong game có lọc theo người và nhóm: svguard menu log", "See it in game with filters by player and kind: svguard menu log"), LogLevel.Info);
    }

    private void CmdAllow(string arg)
    {
        var o = _config.Detection;
        var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string sub = parts.Length > 0 ? parts[0].ToLowerInvariant() : "list";
        if (sub == "groups")
        {
            foreach (var (g, rules) in RuleGroups.Groups) Monitor.Log($"  {g}: {string.Join(", ", rules)}", LogLevel.Info);
            Monitor.Log("  all: mọi luật. Có thể ghi thẳng mã luật (ví dụ tao-tien).", LogLevel.Info);
            return;
        }
        if (sub == "add" && parts.Length >= 3)
        {
            o.AllowedMods[parts[1]] = parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            Helper.WriteConfig(_config); ApplyAllowedModsToAll();
            Monitor.Log(Loc.T($"Đã cho phép mod {parts[1]}: bỏ qua {parts[2]}.", $"Allowed mod {parts[1]}: skipping {parts[2]}."), LogLevel.Info);
            return;
        }
        if (sub == "remove" && parts.Length >= 2)
        {
            var key = o.AllowedMods.Keys.FirstOrDefault(k => string.Equals(k, parts[1], StringComparison.OrdinalIgnoreCase));
            if (key != null) o.AllowedMods.Remove(key);
            Helper.WriteConfig(_config); ApplyAllowedModsToAll();
            Monitor.Log(key != null ? Loc.T($"Đã bỏ {key} khỏi danh sách mod được phép.", $"Removed {key} from the allowed mods list.") : Loc.T($"Không có {parts[1]} trong danh sách.", $"{parts[1]} is not in the list."), LogLevel.Info);
            return;
        }
        Monitor.Log($"Mod được phép: {(o.EnableAllowedMods ? "bật" : "tắt")}, {o.AllowedMods.Count} mục.", LogLevel.Info);
        foreach (var (id, groups) in o.AllowedMods) Monitor.Log($"  {id}: bỏ qua {string.Join(", ", groups)}", LogLevel.Info);
        Monitor.Log("Lệnh: svguard allow add <ModId> <nhóm,nhóm>  |  svguard allow remove <ModId>  |  svguard allow groups. Nhóm: di-chuyen, cay, tien, do, da-quy-qi, nang-luong, than-thiet, cong-cu, ky-nang, all.", LogLevel.Info);
    }

    private readonly Dictionary<long, PeerInfo> _peers = new();

    private void OnPeerConnected(object? sender, PeerConnectedEventArgs e)
    {
        if (!Context.IsMainPlayer || !(_config.CheckPeerMods || _config.Detection.EnableAllowedMods)) return;
        var info = PeerInspector.Inspect(e.Peer, _config);
        _peers[info.Id] = info;
        ApplyAllowedMods(info);
        string name = Game1.getFarmer(info.Id)?.Name ?? info.Id.ToString();
        WriteLog($"PEER farmer={info.Id} name={name} smapi={info.HasSmapi} mods={info.Mods.Count} suspect={string.Join('|', info.Suspect.Select(m => m.Id ?? m.Name))}");
        if (!info.HasSmapi)
        {
            Monitor.Log(Loc.T($"{name} vào ván không có SMAPI: host không thấy được họ cài mod gì.", $"{name} joined without SMAPI: the host can't see which mods they have."), LogLevel.Info);
            Note(EventSeverity.Notice, EventCategory.System, info.Id, name, Loc.T($"{name} vào ván không có SMAPI: host không thấy được họ cài mod gì", $"{name} joined without SMAPI: the host can't see which mods they have"));
        }
        else if (info.Suspect.Count > 0)
        {
            string list = string.Join(", ", info.Suspect.Select(m => m.Name));
            string text = Loc.T($"Guard: {name} có mod đáng chú ý: {list}. Chỉ là cảnh báo, không cộng điểm.", $"Guard: {name} has notable mods: {list}. Warning only, no points.");
            Note(EventSeverity.Warning, EventCategory.System, info.Id, name, Loc.T($"{name} vào ván có mod đáng chú ý: {list} (chỉ cảnh báo, không cộng điểm)", $"{name} joined with notable mods: {list} (warning only, no points)"));
            Monitor.Log(text, LogLevel.Warn);
            Game1.addHUDMessage(new HUDMessage(text, HUDMessage.error_type));
        }
        else
        {
            Monitor.Log($"{name} vào ván với {info.Mods.Count} mod, không có mod đáng chú ý.", LogLevel.Debug);
            Note(EventSeverity.Info, EventCategory.System, info.Id, name, Loc.T($"{name} vào ván với {info.Mods.Count} mod, không có mod đáng chú ý", $"{name} joined with {info.Mods.Count} mods, none notable"));
        }
    }

    private void OpenScoreboard()
    {
        if (!Context.IsWorldReady) { Monitor.Log(Loc.T("Hãy vào ván chơi rồi mở bảng điểm (phím ", "Enter a game first, then open the scoreboard (key ") + _config.ScoreboardKey + Loc.T(" hoặc lệnh 'svguard board').", " or the command 'svguard board')."), LogLevel.Info); return; }
        if (!Context.IsMainPlayer) { Monitor.Log(Loc.T("Bảng điểm chỉ có dữ liệu trên máy host.", "The scoreboard only has data on the host machine."), LogLevel.Info); return; }
        Game1.activeClickableMenu = new ScoreboardMenu(new ScoreboardActions
        {
            IsHost = Context.IsMainPlayer,
            CloseKey = _config.ScoreboardKey.ToKeys(),
            Rows = BuildScoreRows,
            Details = BuildDetails,
            Kick = id => KickById(id),
            ResetScore = id =>
            {
                _engine.Scorer.Reset(id);
                Monitor.Log(Loc.T($"Đã xóa điểm của {Game1.getFarmer(id)?.Name ?? id.ToString()}.", $"Cleared the score of {Game1.getFarmer(id)?.Name ?? id.ToString()}."), LogLevel.Info);
            },
            OpenSettings = () => OpenMenu(),
        });
    }

    private List<ScoreRow> BuildScoreRows()
    {
        int day = (int)Game1.stats.DaysPlayed;
        return Game1.getOnlineFarmers().Select(f =>
        {
            long id = f.UniqueMultiplayerID;
            _peers.TryGetValue(id, out var p);
            return new ScoreRow(id, f.Name, f.IsMainPlayer, IsTrusted(f),
                _engine.Scorer.GetLevel(id, Game1.ticks, day), _engine.Scorer.GetScore(id, Game1.ticks, day),
                p != null && p.Suspect.Count > 0, p != null && !p.HasSmapi);
        }).OrderByDescending(r => r.Score).ThenBy(r => r.IsHost).ToList();
    }

    private List<string> BuildDetails(long id)
    {
        var lines = new List<string>();
        var recent = _engine.Scorer.GetRecent(id);
        if (recent.Count == 0) lines.Add(Loc.T("Chưa có lần nào bị cộng điểm.", "No points have been added yet."));
        else
        {
            lines.Add(Loc.T("Lý do gần đây (mới nhất trước):", "Recent reasons (newest first):"));
            foreach (var f in recent.Reverse().Take(3)) lines.Add($"[{f.RuleId}] +{f.Points:0.#}: {f.Summary}");
        }
        if (_engine.GetDebt(id) > 0) lines.Add($"Nợ hủy ngầm: {_engine.GetDebt(id)}g, trừ {_config.Detection.RevertDebtPercentOfGain}% mỗi khoản tiền vào, chừa {_config.Detection.RevertDebtKeepMoney}g trong ví.");
        if (_peers.TryGetValue(id, out var p)) lines.AddRange(p.Lines());
        return lines;
    }

    private void KickById(long id)
    {
        var f = Game1.getAllFarmers().FirstOrDefault(x => x.UniqueMultiplayerID == id);
        if (f == null || f.IsMainPlayer || !Context.IsMainPlayer || Game1.server == null)
        {
            Monitor.Log(Loc.T("Không kick được người này (không phải farmhand đang online hoặc ván không chạy ở chế độ host).", "Can't kick this player (not an online farmhand, or the game isn't running as host)."), LogLevel.Warn);
            return;
        }
        Game1.server.kick(id);
        Monitor.Log(Loc.T($"Đã kick {f.Name}.", $"Kicked {f.Name}."), LogLevel.Info);
        WriteLog($"KICK farmer={id} name={f.Name} (host bấm trong bảng điểm)");
    }

    private void CmdMods(string arg)
    {
        if (!RequireHost()) return;
        var list = string.IsNullOrWhiteSpace(arg) ? _peers.Values.ToList() : _peers.Values.Where(p => Find(arg)?.UniqueMultiplayerID == p.Id).ToList();
        if (list.Count == 0) { Monitor.Log(Loc.T("Chưa có dữ liệu mod của người chơi nào (chỉ ghi khi họ vào ván lúc mod đang chạy).", "No player mod data yet (only recorded when they join while the mod is running)."), LogLevel.Info); return; }
        foreach (var p in list)
        {
            string name = Game1.getFarmer(p.Id)?.Name ?? p.Id.ToString();
            Monitor.Log($"{name}: " + (p.HasSmapi ? $"{p.Mods.Count} mod: " + string.Join(", ", p.Mods.Select(m => m.Name + (p.Suspect.Contains(m) ? " (đáng chú ý)" : ""))) : "không có SMAPI"), LogLevel.Info);
        }
    }

    // ---------------- Vòng quan sát ----------------

    private bool IsObserved(Farmer f)
    {
        if (f.IsMainPlayer && !_config.ObserveHostForTesting) return false;
        return !IsTrusted(f);
    }

    private bool IsTrusted(Farmer f) =>
        _config.TrustedPlayers.Any(t =>
            string.Equals(t, f.Name, StringComparison.OrdinalIgnoreCase) || t == f.UniqueMultiplayerID.ToString());

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        try { OnUpdateTickedCore(e); }
        catch (Exception ex) { RecordError("vòng chụp", ex); }   // lưới an toàn cuối: bước nào lọt ra ngoài cũng không làm SMAPI gỡ sự kiện hay lặp lỗi mỗi tick
    }

    private void OnUpdateTickedCore(UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady) return;
        if (!Context.IsMainPlayer)
        {
            if (!_notedNotHost)
            {
                Monitor.Log(Loc.T("Bạn không phải host của ván này nên mod không theo dõi gì.", "You are not the host of this game, so the mod watches nothing."), LogLevel.Info);
                _notedNotHost = true;
            }
            return;
        }
        if (!e.IsMultipleOf((uint)Math.Max(1, _config.SnapshotIntervalTicks))) return;
        if (!Context.IsMultiplayer && !_config.ObserveHostForTesting) return;

        long tick = Game1.ticks;
        var farmers = Game1.getOnlineFarmers().Where(IsObserved).ToList();

        // Chỉ quan sát: móc sự kiện nguồn Đá quý hợp lệ, không sửa gì trong game.
        _qiGems.Hook();
        var claims = _qiGems.DrainClaims();
        var teamGrants = _qiGems.DrainTeamGrants();
        var moneyClaims = _qiGems.DrainMoneyClaims();
        if (farmers.Count == 0) return;

        Guard("nguồn hợp lệ", () => {
        foreach (var c in claims)
        {
            var who = farmers.FirstOrDefault(f => f.UniqueMultiplayerID == c.FarmerId);
            if (who == null) continue; // người này không được theo dõi (host, người tin tưởng)
            _engine.NotifyQiGemClaim(c.FarmerId, c.Amount, c.Tick, c.Source);
            LogSource(who, c.Amount, c.Source);
        }
        foreach (var m in moneyClaims)
        {
            var who = farmers.FirstOrDefault(f => f.UniqueMultiplayerID == m.FarmerId);
            if (who == null) continue;
            _engine.NotifyOrderMoney(m.FarmerId, m.Gold, m.Tick);
            Monitor.Log($"Nguồn hợp lệ: +{m.Gold}g tiền thưởng cho {who.Name} ({m.Source})", LogLevel.Debug);
            WriteLog($"SOURCE order-money farmer={m.FarmerId} gold={m.Gold} source={m.Source}");
        }
        _sources.Poll(farmers, _engine, tick, (who, what) =>
        {
            Monitor.Log($"Nguồn hợp lệ: {who.Name}: {what}", LogLevel.Debug);
            WriteLog($"SOURCE player-side farmer={who.UniqueMultiplayerID} {what}");
        });
        foreach (var alert in _engine.ObserveWalnuts(GameSampler.SampleWalnuts(tick))) AlertWalnut(alert);
        foreach (var g in teamGrants)
        {
            _engine.NotifyQiGemTeamGrant(farmers.Select(f => f.UniqueMultiplayerID), g.Amount, g.Tick);
            WriteLog($"SOURCE qi-gems team-event amount={g.Amount} farmers={string.Join(',', farmers.Select(f => f.UniqueMultiplayerID))}");
            Monitor.Log($"Nguồn hợp lệ: +{g.Amount} Đá quý cho đội (sự kiện addQiGemsToTeam)", LogLevel.Debug);
        }
        });

        bool sharedWallet = !Game1.player.team.useSeparateWallets.Value;   // ví chung: nạp thêm host chỉ để học nguồn hợp lệ (bán đồ, giao hàng của host)
        Guard("bản đồ và cây", () => {
        var world = GameSampler.SampleWorld(
            farmers.Select(f => f.currentLocation).Concat(sharedWallet && Context.IsMainPlayer ? new[] { Game1.player.currentLocation } : Array.Empty<GameLocation>()).Where(l => l != null).Cast<GameLocation>());
        // Ai đứng ở địa điểm có cây: farmhand được theo dõi hay người khác (host): để quy lỗi khi cây lớn giữa ngày
        foreach (var online in Game1.getOnlineFarmers())
        {
            string? at = online.currentLocation?.NameOrUniqueName;
            if (at == null || !(world.Crops.ContainsKey(at) || world.WateredTiles.ContainsKey(at))) continue;
            if (!world.CropPresence.TryGetValue(at, out var pres)) world.CropPresence[at] = pres = new CropPresence();
            if (IsObserved(online)) pres.Observed.Add(online.UniqueMultiplayerID); else pres.OtherPresent = true;
        }
        if (_dayTransition) { world.Crops.Clear(); world.WateredTiles.Clear(); world.Machines.Clear(); world.Animals.Clear(); world.Buildings.Clear(); }   // đang chuyển ngày: không so sánh cây và đất tưới
        _engine.BeginRound(world, tick);
        foreach (var ow in _engine.TakeCropOverwrites())
            Note(EventSeverity.Warning, EventCategory.Action, ow.FarmerId, ow.FarmerName, EventText.CropOverwrite(ow.FarmerName, ow.Consecutive, ow.SwitchedToKill), $"ow|{ow.FarmerId}");
        foreach (var ta in _engine.TakeNotices()) { Note(EventSeverity.Notice, EventCategory.Caught, 0, "", ta.Text, "team-alert"); WriteLog("TEAM-ALERT " + ta.Text); }
        foreach (var ca in _engine.TakeCropAlerts())
        {
            Note(EventSeverity.Notice, EventCategory.Caught, 0, "", Loc.T($"{Loc.Tr(ca.What)} ở {ca.Location} ({ca.Count}) nhưng không rõ ai làm vì có host hoặc nhiều người ở đó", $"{Loc.Tr(ca.What)} at {ca.Location} ({ca.Count}) but it's unclear who did it because the host or several players were there"), $"cg|{ca.Location}|{ca.What}");
            string line = $"CROP-GROWTH location={ca.Location} count={ca.Count} ({ca.What}, không quy được cho ai: nhiều người hoặc có host ở đó)";
            WriteLog(line);
            Monitor.Log("[cay-lon-nhanh] " + line, LogLevel.Warn);
        }

        });
        var samples = new List<(Farmer farmer, PlayerSample sample)>();
        foreach (var f in farmers)
        {
            try { samples.Add((f, GameSampler.SampleFarmer(f, tick))); }
            catch (Exception ex) { RecordError($"đọc dữ liệu {f.Name}", ex); }   // lỗi đọc một người không làm mất người khác
        }
        Guard("theo dõi rương", () => { if (_config.Detection.EnableChestWatch) HandleChestDeposits(_chestWatcher.Poll(samples, Game1.getOnlineFarmers()), tick); });   // trước Observe: việc cất rương phải được báo cho sổ cái trước lần giảm đồ
        foreach (var (farmer, sample) in samples)
        {
            try
            {
            HealthCheckOnce(sample);
            var result = _engine.Observe(sample);
            foreach (var finding in result.Findings) HandleFinding(finding);
            foreach (var planned in result.PlannedReverts) LogRevertPlan(planned, tick);
            if (result.Escalated is { } level) Alert(farmer, level);
            if (result.RevertIneffective)
            {
                Monitor.Log(Loc.T($"Hủy ngầm không có tác dụng với {farmer.Name} (máy của họ ghi đè phần vừa hủy): đã ngừng hủy với người này.", $"Silent revert has no effect on {farmer.Name} (their machine overwrites what was reverted): stopped reverting for this player."), LogLevel.Warn);
                WriteLog($"REVERT-INEFFECTIVE farmer={farmer.UniqueMultiplayerID} số dư={farmer.Money}g");
                Note(EventSeverity.Warning, EventCategory.Action, farmer.UniqueMultiplayerID, farmer.Name, EventText.RevertIneffective(farmer.Name));
            }
            }
            catch (Exception ex) { RecordError($"phân tích {farmer.Name}", ex); }
        }
        Guard("ví chung, phạt", () => {

        if (sharedWallet && Context.IsMainPlayer) _engine.Observe(GameSampler.SampleFarmer(Game1.player, tick, sourceOnly: true));
        _engine.EndRound(tick);
        foreach (var ta in _engine.TakeTeamMoneyAlerts())
        {
            var suspects = _peers.Values.Where(p => p.Suspect.Count > 0).Select(p => Game1.getFarmer(p.Id)?.Name ?? p.Id.ToString()).ToList();
            string who = suspects.Count > 0 ? Loc.T($" Người có mod đáng chú ý: {string.Join(", ", suspects)}.", $" Players with notable mods: {string.Join(", ", suspects)}.") : "";
            string text = Loc.T($"Tiền chung của đội tăng {ta.Gold:N0}g mà không ghép được với đồ đã bán hay tiền giao hàng của ai (ví chung nên không biết ai làm).{who}", $"The team's shared money rose by {ta.Gold:N0}g without matching anyone's sold items or shipping money (shared wallet, so it can't tell who did it).{who}");
            WriteLog($"TEAM-MONEY gold={ta.Gold} day={ta.Day} time={ta.TimeOfDay} suspects={string.Join('|', suspects)}");
            Monitor.Log("[tien-chung] " + text, LogLevel.Warn);
            Note(EventSeverity.Warning, EventCategory.Caught, 0, "", text, $"team-money");
        }
        foreach (var fine in _engine.TakeFines())
            LogDebt("DEBT-FINE", fine.FarmerId, fine.FarmerName, fine.Amount, $"phạt: {fine.Reason}");
        });

        // Hủy ngầm (tùy chọn): thực hiện các việc đã tới hạn. Không báo lên màn hình, không nhắn cho người chơi.
        Guard("hủy tiền", () => { if (_config.Detection.EnableStealthRevert) RunReverts(_engine.TakeDueReverts(tick), farmers, tick); });
        Guard("hủy cây", () => { RunCropReverts(tick); });
        Guard("lấy đồ khỏi rương", () => { RunChestReverts(tick); });
        Guard("ghi người trồng", () => { _penalties.TagPlanters(farmers, Game1.getOnlineFarmers()); });
        Guard("sửa máy, vật nuôi", () => { RunWorldFixes(tick); });
        Guard("phạt máy", () => { if (tick - _lastMachinePass >= 120) { _lastMachinePass = tick; _penalties.SlowMachines(); } });
        Guard("trừ nợ", () => { RunDebtPayments(farmers, tick); });
        Guard("ghi hàng chờ", () => { SavePendingRevertsIfChanged(); });
        Guard("ghi nhật ký", () => { SaveFeed(); });
        foreach (var (step, count, last) in _engine.TakeNewErrors()) { Monitor.Log($"Lỗi ở lõi, bước \"{step}\" (lần {count}): {last}. Các bước và người chơi khác vẫn chạy. Chi tiết: svguard doctor.", LogLevel.Error); WriteLog($"ERROR core step={step} count={count} {last}"); }
    }

    private bool _dayTransition;

    private void OnDayEnding(object? sender, DayEndingEventArgs e)
    {
        _dayTransition = true;   // cây lớn hợp lệ lúc qua ngày: không so sánh cho tới khi ngày mới bắt đầu
        _engine.NotifyDayTransition();
        if (!Context.IsMainPlayer) return;
        _penalties.BeforeNewDay();   // hình phạt đồ của người cheat (nếu bật): vật nuôi kém hơn, chụp cây sẽ không lớn
        SaveFeed(force: true);
        foreach (var f in Game1.getOnlineFarmers().Where(IsObserved))
            _engine.NotifyShippingPayout(f.UniqueMultiplayerID, GameSampler.ShippingValue(f));
        if (!Game1.player.team.useSeparateWallets.Value) _engine.NotifyShippingPayout(Game1.player.UniqueMultiplayerID, GameSampler.ShippingValue(Game1.player));   // ví chung: tiền giao hàng của host cũng là nguồn hợp lệ
        foreach (var i in _engine.EndOfDay(Game1.ticks))
            LogDebt("DEBT-INTEREST", i.FarmerId, i.FarmerName, i.Amount, "lãi cuối ngày");
        RunDebtPayments(Game1.getOnlineFarmers().ToList(), Game1.ticks);   // khoản trả tối thiểu cuối ngày (nếu bật)
    }

    // ---------------- Phản ứng ----------------

    /// <summary>Óc chó vàng là số chung của đội: chỉ báo host (log và màn hình), không cộng điểm cho người chơi nào.</summary>
    private void AlertWalnut(WalnutAlert a)
    {
        string text = Loc.T($"Guard: {a.Summary}. Số chung của đội, không rõ ai làm.", $"Guard: {a.Summary}. Team-wide number, unclear who did it.");
        Monitor.Log($"[{a.Kind}] {a.Summary}. {a.Explanation}", LogLevel.Warn);
        WriteLog($"WALNUT {a.Kind} :: {a.Summary}. {a.Explanation}");
        Note(EventSeverity.Notice, EventCategory.System, 0, "", Loc.T($"Óc chó vàng của đội: {a.Summary} (số chung của đội, không rõ ai làm)", $"Team Golden Walnuts: {a.Summary} (team-wide number, unclear who did it)"));
        Game1.addHUDMessage(new HUDMessage(text, HUDMessage.error_type));
    }

    private void LogSource(Farmer who, int amount, string source)
    {
        Monitor.Log($"Nguồn hợp lệ: +{amount} Đá quý cho {who.Name} ({source})", LogLevel.Debug);
        WriteLog($"SOURCE qi-gems farmer={who.UniqueMultiplayerID} amount={amount} source={source}");
    }

    private void HandleFinding(Finding f)
    {
        if (f.Points < _config.MinPointsToLog) return;
        Monitor.Log($"[{f.RuleId}] {f.Summary} (+{f.Points:0.0} điểm)", LogLevel.Debug);
        WriteLog($"FINDING {f.RuleId} farmer={f.FarmerId} points={f.Points:0.00} :: {f.Explanation}");
        var (fsev, ftext) = EventText.Describe(f);
        string body = f.Summary.Length > 4 ? f.Summary.Substring(f.FarmerName.Length + 1) : f.Summary;
        Note(fsev, EventCategory.Caught, f.FarmerId, f.FarmerName, ftext, $"f|{f.FarmerId}|{f.RuleId}|{new string(body.Where(c => !char.IsDigit(c)).Take(16).ToArray())}",
            UndoKinds.Score, UndoPayload.Encode(("farmer", f.FarmerId), ("points", f.Points)));
    }

    private void Alert(Farmer farmer, ScoreLevel level)
    {
        double score = _engine.Scorer.GetScore(farmer.UniqueMultiplayerID, Game1.ticks, (int)Game1.stats.DaysPlayed);
        string name = farmer.Name;
        string text = Loc.T($"Guard: {name} đáng ngờ, mức {Messages.LevelName(level)} ({score:0} điểm). Xem: svguard explain {name}", $"Guard: {name} is suspicious, level {Messages.LevelName(level)} ({score:0} points). See: svguard explain {name}");
        if (level >= ScoreLevel.High) text += $" · Kick: svguard kick {name}";

        Monitor.Log(text, LogLevel.Warn);
        WriteLog($"ALERT level={level} farmer={farmer.UniqueMultiplayerID} score={score:0.0}");
        Note(level >= ScoreLevel.High ? EventSeverity.Danger : EventSeverity.Warning, EventCategory.Caught, farmer.UniqueMultiplayerID, name, EventText.LevelReached(name, level, score));

        if (level >= _config.HudAlertMinLevel)
            Game1.addHUDMessage(new HUDMessage(text, HUDMessage.error_type));

        if (_config.Mode == GuardMode.Warn && level >= ScoreLevel.Medium && !farmer.IsMainPlayer)
        {
            Game1.Multiplayer.sendChatMessage(
                LocalizedContentManager.CurrentLanguageCode,
                Loc.T("Host đang dùng Stardew Valley Guard và thấy tiền hoặc đồ của bạn tăng bất thường. Hãy dừng nếu bạn đang dùng menu cheat.", "The host is using Stardew Valley Guard and sees your money or items rising abnormally. Please stop if you are using a cheat menu."),
                farmer.UniqueMultiplayerID);
        }
    }

    private void WriteLog(string line)
    {
        if (!_config.WriteLogFile) return;
        try
        {
            Directory.CreateDirectory(_logDir);
            string file = Path.Combine(_logDir, $"guard-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            Monitor.Log($"Không ghi được log: {ex.Message}", LogLevel.Trace);
        }
    }

    // ---------------- Lệnh trong console SMAPI ----------------

    private void OnCommand(string command, string[] args)
    {
        string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
        string rest = string.Join(' ', args.Skip(1));

        switch (sub)
        {
            case "status": CmdStatus(); break;
            case "explain": CmdExplain(rest); break;
            case "kick": CmdKick(rest); break;
            case "reset": CmdReset(rest); break;
            case "menu": CmdMenu(rest); break;
            case "allow": CmdAllow(rest); break;
            case "log": CmdLog(rest); break;
            case "undo": CmdUndo(rest); break;
            case "doctor": CmdDoctor(); break;
            case "report": CmdReport(); break;
            case "board": OpenScoreboard(); break;
            case "mods": CmdMods(rest); break;
            case "revert": CmdRevert(rest); break;
            default:
                Monitor.Log(Loc.English ?
                    "svguard status            show players' suspicion scores\n" +
                    "svguard explain <name|id>  show why a player got points\n" +
                    "svguard kick <name|id>     kick a player (host only)\n" +
                    "svguard reset <name|id>    clear a player's score (after a confirmed false alarm)\n" +
                    "svguard board             open the on-screen scoreboard (key F8): each player's score, kick in game\n" +
                    "svguard mods [name|id]     show players' SMAPI mod lists (notable mods are marked)\n" +
                    "svguard revert [now|forgive <name|id>]  show pending silent reverts, debts and expected times; now = run immediately (for testing); forgive = forgive debt\n" +
                    "svguard doctor             self-check: which rules can't read data, caught errors, files, players\n" +
                    "svguard report             bundle logs, config, mod list and doctor result into a zip (machine paths hidden) for bug reports\n" +
                    "svguard undo [number]      undo a log row after a mistaken penalty (no number: list them); there is also an Undo button in the Log tab\n" +
                    "svguard log [rows]         print the latest events (in game: svguard menu log)\n" +
                    "svguard allow [add <ModId> <group>|remove <ModId>|groups]  allowed mods: skip rules for players with valid mods\n" +
                    "svguard menu [open|on|off|check|log] open the settings menu (check: measure text overflow) (key ` or ~), or turn the menu key and Generic Mod Config Menu on or off" :
                    "svguard status            xem điểm nghi ngờ của người chơi\n" +
                    "svguard explain <tên|id>  xem lý do các lần bị cộng điểm\n" +
                    "svguard kick <tên|id>     kick người chơi (chỉ host)\n" +
                    "svguard reset <tên|id>    xóa điểm của người chơi (khi đã xác nhận bắt nhầm)\n" +
                    "svguard board             mở bảng điểm trên màn hình (phím F8): điểm từng người, kick ngay trong game\n" +
                    "svguard mods [tên|id]     xem danh sách mod SMAPI của người chơi (mod đáng chú ý được đánh dấu)\n" +
                    "svguard revert [now|forgive <tên|id>]  xem việc hủy ngầm đang chờ, nợ và giờ dự kiến; now = thực hiện ngay (khi thử); forgive = tha nợ\n" +
                    "svguard doctor             tự kiểm tra: luật nào không đọc được dữ liệu, lỗi đã bắt được, file, người chơi\n" +
                    "svguard report             gom log, cấu hình, danh sách mod, kết quả doctor vào một file zip (đã che đường dẫn máy) để gửi khi báo lỗi\n" +
                    "svguard undo [số]            hoàn tác một dòng nhật ký khi phạt nhầm (không có số: liệt kê); cũng có nút Hoàn tác ở tab Nhật ký\n" +
                    "svguard log [số dòng]       in các sự kiện gần nhất (xem trong game: svguard menu log)\n" +
                    "svguard allow [add <ModId> <nhóm>|remove <ModId>|groups]  mod được phép: bỏ qua luật cho người cài mod hợp lệ\n" +
                    "svguard menu [open|on|off|check|log] mở menu cài đặt (check: đo chữ tràn) (phím ` hoặc ~), hoặc bật/tắt phím mở menu và tích hợp Generic Mod Config Menu",
                    LogLevel.Info);
                break;
        }
    }

    private bool RequireHost()
    {
        if (Context.IsWorldReady && Context.IsMainPlayer) return true;
        Monitor.Log("Lệnh này chỉ dùng được khi bạn là host và đã vào ván chơi.", LogLevel.Warn);
        return false;
    }

    private Farmer? Find(string arg)
    {
        if (string.IsNullOrWhiteSpace(arg)) return null;
        return Game1.getAllFarmers().FirstOrDefault(f =>
            f.UniqueMultiplayerID.ToString() == arg || string.Equals(f.Name, arg, StringComparison.OrdinalIgnoreCase));
    }

    private void CmdStatus()
    {
        if (!RequireHost()) return;
        int day = (int)Game1.stats.DaysPlayed;
        var list = Game1.getOnlineFarmers().Where(f => !f.IsMainPlayer || _config.ObserveHostForTesting).ToList();
        if (list.Count == 0) { Monitor.Log("Chưa có farmhand nào đang online.", LogLevel.Info); return; }
        foreach (var f in list)
        {
            long id = f.UniqueMultiplayerID;
            string note = IsTrusted(f) ? " (tin tưởng, bỏ qua)" : _engine.IsMoneyRuleSkipped(id) ? " (ví chung: luật tiền tắt)" : "";
            Monitor.Log(
                $"{f.Name} [{id}]: mức {Messages.LevelName(_engine.Scorer.GetLevel(id, Game1.ticks, day))}, " +
                $"{_engine.Scorer.GetScore(id, Game1.ticks, day):0.0} điểm{note}", LogLevel.Info);
        }
    }

    private void CmdExplain(string arg)
    {
        if (!RequireHost()) return;
        var f = Find(arg);
        if (f == null) { Monitor.Log("Không tìm thấy người chơi. Cú pháp: svguard explain <tên|id>", LogLevel.Warn); return; }
        var recent = _engine.Scorer.GetRecent(f.UniqueMultiplayerID);
        if (recent.Count == 0) { Monitor.Log($"{f.Name} chưa có lần nào bị cộng điểm.", LogLevel.Info); return; }
        foreach (var x in recent.TakeLast(10))
            Monitor.Log($"[{x.RuleId}] +{x.Points:0.0}: {x.Explanation}", LogLevel.Info);
    }

    private void CmdKick(string arg)
    {
        if (!RequireHost()) return;
        var f = Find(arg);
        if (f == null || f.IsMainPlayer) { Monitor.Log("Không tìm thấy farmhand này (không kick được host).", LogLevel.Warn); return; }
        if (Game1.server == null) { Monitor.Log("Ván này không chạy ở chế độ host nhiều người.", LogLevel.Warn); return; }
        Game1.server.kick(f.UniqueMultiplayerID);
        Monitor.Log($"Đã kick {f.Name}.", LogLevel.Info);
        WriteLog($"KICK farmer={f.UniqueMultiplayerID} name={f.Name} (host chạy lệnh)");
    }

    private void CmdReset(string arg)
    {
        if (!RequireHost()) return;
        var f = Find(arg);
        if (f == null) { Monitor.Log("Không tìm thấy người chơi.", LogLevel.Warn); return; }
        _engine.Scorer.Reset(f.UniqueMultiplayerID);
        Monitor.Log($"Đã xóa điểm của {f.Name}.", LogLevel.Info);
    }
}
