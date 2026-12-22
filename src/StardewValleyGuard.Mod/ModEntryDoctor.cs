using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Tự chẩn đoán: luật nào đang bật nhưng không đọc được dữ liệu của người chơi (nên im lặng không chạy), lỗi đã bắt được, trạng thái file và người chơi.
/// Mỗi người chơi cũng được kiểm tra một lần khi mod thấy họ lần đầu trong phiên và cảnh báo ngay nếu có luật không chạy được.
/// </summary>
internal sealed partial class ModEntry
{
    private readonly HealthMonitor _health = new();

    private void HealthCheckOnce(PlayerSample s)
    {
        var fatal = _health.Check(s, _config.Detection);   // null: người này còn đang tải vào ván hay còn trong thời gian chờ
        if (fatal == null) return;
        if (fatal.Count == 0) { WriteLog($"HEALTH farmer={s.FarmerId} name={s.Name} đọc đủ dữ liệu cho mọi luật đang bật"); return; }
        string rules = string.Join(", ", fatal.Select(i => i.Rule));
        WriteLog($"HEALTH farmer={s.FarmerId} name={s.Name} KHÔNG ĐỌC ĐƯỢC dữ liệu cho: {rules}");
        Monitor.Log($"Cảnh báo: không đọc được dữ liệu của {s.Name} cho các luật: {rules}. Các luật này không chạy với người này. Chạy svguard doctor để biết chi tiết.", LogLevel.Warn);
        Note(EventSeverity.Warning, EventCategory.System, s.FarmerId, s.Name, $"Mod không đọc được dữ liệu của {s.Name} cho các luật: {rules} (các luật này không chạy với họ; chi tiết: svguard doctor)", $"health|{s.FarmerId}");
    }

    private List<string>? _doctorCapture;

    private void DoctorLog(string text, LogLevel level)
    {
        _doctorCapture?.Add((level == LogLevel.Warn ? "[!] " : "") + text);
        Monitor.Log(text, level);
    }

    private void CmdDoctor()
    {
        int problems = 0;
        void Ok(string t) => DoctorLog("  [OK] " + t, LogLevel.Info);
        void Note2(string t) => DoctorLog("  [lưu ý] " + t, LogLevel.Info);
        void Bad(string t) { problems++; DoctorLog("  [LỖI] " + t, LogLevel.Warn); }

        DoctorLog("=== svguard doctor: kiểm tra mod ===", LogLevel.Info);
        DoctorLog($"Phiên bản: SMAPI {Constants.ApiVersion}, game {Game1.version}.", LogLevel.Info);
        if (!Context.IsWorldReady) { DoctorLog("Chưa vào ván chơi: vào ván (là host) rồi chạy lại để kiểm tra dữ liệu người chơi.", LogLevel.Warn); }
        else
        {
            if (!Context.IsMainPlayer) Bad("Bạn không phải host của ván này: mod không theo dõi gì.");
            else Ok(Context.IsMultiplayer ? "Bạn là host của ván nhiều người." : "Ván một người: mod chỉ chạy khi có farmhand (hoặc bật ObserveHostForTesting để thử).");
            bool shared = !Game1.player.team.useSeparateWallets.Value;
            if (shared) Note2("Ván dùng ví chung: luật tiền theo từng người, hủy ngầm tiền và phạt tiền không chạy; chỉ có cảnh báo tiền chung tăng không rõ nguồn.");
            else Ok("Ván dùng ví riêng: đầy đủ luật tiền, hủy ngầm và phạt tiền.");
        }

        DoctorLog("Đọc trường game:", LogLevel.Info);
        if (GameSampler.BuffReflectionOk) Ok("trường buff CombinedEffects đọc được qua reflection"); else Bad("không tìm thấy trường CombinedEffects của BuffManager (game đổi cấu trúc?): luật buff tốc độ và năng lượng tối đa không chạy");
        int known = GameSampler.KnownBuffCount;
        if (known > 0) Ok($"dữ liệu buff của game: {known} mã"); else Bad("không đọc được Data/Buffs: mã buff lạ sẽ bị báo nhầm");

        if (Context.IsWorldReady && Context.IsMainPlayer)
        {
            DoctorLog("Người chơi đang online:", LogLevel.Info);
            foreach (var f in Game1.getOnlineFarmers())
            {
                string role = f.IsMainPlayer ? "host" : IsTrusted(f) ? "được tin" : "quan sát";
                try
                {
                    var s = GameSampler.SampleFarmer(f, Game1.ticks);
                    var issues = DataHealth.Evaluate(s, _config.Detection);
                    var fatal = issues.Where(i => i.Fatal).ToList();
                    if (fatal.Count == 0) Ok($"{f.Name} ({role}): đọc đủ dữ liệu cho mọi luật đang bật");
                    else foreach (var i in fatal) Bad($"{f.Name} ({role}): luật {i.Rule} không chạy: {i.Reason}");
                    foreach (var i in issues.Where(i => !i.Fatal)) Note2($"{f.Name} ({role}): {i.Rule}: {i.Reason}");
                }
                catch (Exception ex) { Bad($"{f.Name} ({role}): lỗi khi đọc dữ liệu: {ex.Message}"); }
            }
            try
            {
                var loc = Game1.player.currentLocation;
                if (loc != null)
                {
                    var w = GameSampler.SampleWorld(new[] { loc });
                    int crops = w.Crops.Values.Sum(c => c.Count);
                    Ok($"bản đồ {loc.NameOrUniqueName}: đọc được {crops} cây, {w.WateredTiles.GetValueOrDefault(loc.NameOrUniqueName)} ô đất đã tưới, {w.Machines.Count} máy đang chạy, {w.Animals.Count} vật nuôi, {w.Buildings.Count} công trình");
                }
            }
            catch (Exception ex) { Bad($"không đọc được bản đồ của host: {ex.Message}"); }

            DoctorLog("Danh sách mod của người chơi (SMAPI):", LogLevel.Info);
            if (_peers.Count == 0) Note2("chưa có farmhand nào vào ván (hoặc tắt CheckPeerMods và danh sách mod được phép).");
            foreach (var p in _peers.Values)
            {
                string name = Game1.getFarmer(p.Id)?.Name ?? p.Id.ToString();
                if (!p.HasSmapi) Note2($"{name}: không có SMAPI, host không thấy được mod của họ.");
                else Ok($"{name}: {p.Mods.Count} mod" + (p.Suspect.Count > 0 ? $", mod đáng chú ý: {string.Join(", ", p.Suspect.Select(m => m.Name))}" : "") +
                        (_engine.ExemptRules(p.Id).Count > 0 ? $", bỏ qua luật: {string.Join(", ", _engine.ExemptRules(p.Id).OrderBy(r => r))}" : ""));
            }
        }

        DoctorLog("Trạng thái:", LogLevel.Info);
        var errors = _errors.Concat(_engine.EngineErrors.Select(kv => new KeyValuePair<string, (int count, string last)>("lõi: " + kv.Key, kv.Value))).ToList();
        if (errors.Count == 0) Ok("chưa bắt được lỗi nào trong phiên này");
        else foreach (var (step, (count, last)) in errors) Bad($"bước \"{step}\" đã lỗi {count} lần (gần nhất: {last}). Các bước và người chơi khác vẫn chạy.");
        Ok($"hàng chờ hủy: {_engine.PendingReverts}, nợ: {_engine.Debts.Count} người, hình phạt lên đồ: {(Context.IsWorldReady ? _engine.PenalizedFarmers((int)Game1.stats.DaysPlayed).Count : 0)} người, nhật ký: {_feed.Count} dòng");
        foreach (var file in new[] { "pending-reverts.json", "event-feed.json" })
        {
            string path = Path.Combine(Helper.DirectoryPath, file);
            if (File.Exists(path)) Ok($"{file}: có, {new FileInfo(path).Length / 1024.0:0.#} KB, ghi lần cuối {File.GetLastWriteTime(path):dd/MM HH:mm}");
            else Note2($"{file}: chưa có (sẽ được tạo khi có dữ liệu cần ghi)");
        }
        var o = _config.Detection;
        Ok(ReactionSummary() + $" (hủy ngầm {(o.EnableStealthRevert ? "BẬT" : "tắt")}, phạt tiền {(o.EnableMovementFine ? "BẬT" : "tắt")}, hủy cây {(o.RevertCropGrowth ? "BẬT" : "tắt")}, phạt lên đồ {(o.PenaltySlowMachines || o.PenaltySlowCrops || o.PenaltyHurtAnimals ? "BẬT" : "tắt")}, thu nợ từ ví {(o.FineTakeFromWallet ? "bật" : "tắt")})");
        DoctorLog(problems == 0 ? "=> Không thấy vấn đề. (Luật không báo gì nghĩa là không thấy cheat, không phải chắc chắn không có.)" : $"=> {problems} vấn đề cần xem (dòng [LỖI] ở trên).", problems == 0 ? LogLevel.Info : LogLevel.Warn);
        WriteLog($"DOCTOR problems={problems}");
    }
}

internal sealed partial class ModEntry
{
    /// <summary>Các phản ứng đang bật (tên ngắn); rỗng nếu mod chỉ ghi nhận và báo. Dùng cho dòng log lúc tải mod và cho svguard doctor.</summary>
    private List<string> ActiveReactions()
    {
        var o = _config.Detection;
        var l = new List<string>();
        if (o.EnableStealthRevert) l.Add("hủy ngầm");
        if (o.EnableMovementFine) l.Add("phạt tiền");
        if (o.RevertCropGrowth) l.Add("hủy cây");
        if (o.PenaltySlowMachines || o.PenaltySlowCrops || o.PenaltyHurtAnimals) l.Add("phạt lên đồ");
        if (o.ReactFastMachine || o.ReactAnimalFriendship) l.Add("tự sửa máy/vật nuôi");
        if (o.FineTakeFromWallet) l.Add("thu nợ từ ví");
        return l;
    }

    private string ReactionSummary()
    {
        var a = ActiveReactions();
        return a.Count == 0 ? "phản ứng: không có (chỉ ghi nhận và báo)" : "phản ứng đang BẬT: " + string.Join(", ", a);
    }
}

internal sealed partial class ModEntry
{
    /// <summary>Ghi một dòng cảnh báo vào log SMAPI nếu có tính năng thử nghiệm đang bật (lúc tải mod và mỗi khi Lưu cài đặt).</summary>
    private void WarnExperimentalOn()
    {
        var o = _config.Detection;
        bool debtMatters = o.EnableStealthRevert || o.EnableMovementFine;   // nợ và thu nợ chỉ có tác dụng khi có phản ứng tiền
        var on = ConfigSchema.Build(() => _config)
            .Where(d => d.RiskText != null && d.Kind == OptionKind.Bool && d.GetBool!())
            .Where(d => debtMatters || (d.Label != "Trừ dần nợ" && d.Label != "Thu nợ thẳng từ ví"))
            .Select(d => d.Label).ToList();
        if (on.Count == 0) return;
        Monitor.Log("Cảnh báo: đang bật tính năng thử nghiệm, có thể bắt nhầm hoặc trừ nhầm tiền người chơi: " + string.Join(", ", on) + ". Tắt trong menu (phím ~), tab Luật hoặc Phản ứng.", LogLevel.Warn);
    }
}
