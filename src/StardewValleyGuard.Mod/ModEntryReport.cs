using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using StardewModdingAPI;
using StardewValley;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// <c>svguard report</c>: gom mọi thứ cần để tái hiện lỗi vào một file zip để người dùng gửi cho tác giả.
/// Có: kết quả doctor, các log gần nhất, nhật ký sự kiện, hàng chờ hủy, cấu hình, danh sách mod và phiên bản.
/// Đường dẫn trên máy, tên máy và email được che; KHÔNG có file save. Tên nhân vật và ID người chơi trong game được giữ.
/// </summary>
internal sealed partial class ModEntry
{
    private const int ReportLogDays = 3;

    private void CmdReport()
    {
        try
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmm");
            string zipPath = Path.Combine(Helper.DirectoryPath, $"svguard-report-{stamp}.zip");

            var known = new List<(string, string)>
            {
                (Helper.DirectoryPath, "<mod>"),
                (Constants.GamePath, "<game>"),
                (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "<home>"),
                (Constants.DataPath, "<appdata-game>"),
            };
            string Hide(string t) => ReportRedactor.Redact(t, known, Environment.MachineName);

            // doctor chạy một lần và được ghi lại (cũng in ra console như bình thường)
            _doctorCapture = new List<string>();
            try { CmdDoctor(); }
            finally { }
            string doctor = string.Join(Environment.NewLine, _doctorCapture);
            _doctorCapture = null;

            var files = new List<(string Name, string Text)>
            {
                ("summary.txt", Hide(BuildReportSummary())),
                ("doctor.txt", Hide(doctor)),
            };

            string Read(string path) { try { return File.Exists(path) ? File.ReadAllText(path) : ""; } catch (Exception ex) { return "(không đọc được: " + ex.Message + ")"; } }
            foreach (var name in new[] { "config.json", "event-feed.json", "pending-reverts.json" })
            {
                string t = Read(Path.Combine(Helper.DirectoryPath, name));
                if (t.Length > 0) files.Add((name, Hide(t)));
            }
            if (Directory.Exists(_logDir))
                foreach (var log in ReportRedactor.PickRecentLogs(Directory.GetFiles(_logDir), ReportLogDays).OrderBy(x => x))
                    files.Add(("logs/" + Path.GetFileName(log), Hide(Read(log))));

            if (File.Exists(zipPath)) File.Delete(zipPath);
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                foreach (var (name, text) in files)
                {
                    var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                    using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                    w.Write(text);
                }

            Monitor.Log("=== svguard report ===", LogLevel.Info);
            Monitor.Log($"Đã tạo file báo cáo: {zipPath}", LogLevel.Alert);
            Monitor.Log($"Gồm {files.Count} file: {string.Join(", ", files.Select(f => f.Name))}.", LogLevel.Info);
            Monitor.Log("Đường dẫn trên máy, tên máy và email đã được che; không có file save. Tên nhân vật và ID người chơi trong game được giữ để tái hiện lỗi.", LogLevel.Info);
            Monitor.Log("Khi báo lỗi trên GitHub, hãy đính kèm file zip này và link log SMAPI (mở https://smapi.io/log, dán nội dung file SMAPI-latest.txt trong thư mục ErrorLogs, bấm Parse, gửi link).", LogLevel.Info);
            WriteLog($"REPORT zip={Path.GetFileName(zipPath)} files={files.Count}");
        }
        catch (Exception ex)
        {
            _doctorCapture = null;
            Monitor.Log($"Không tạo được file báo cáo: {ex.Message}", LogLevel.Error);
        }
    }

    private string BuildReportSummary()
    {
        var sb = new StringBuilder();
        void L(string s) => sb.AppendLine(s);
        L("Stardew Valley Guard: báo cáo");
        L($"Thời điểm: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        L($"Mod: {ModManifest.Version}, chế độ {_config.Mode}");
        L($"SMAPI: {Constants.ApiVersion}, game: {Game1.version}, hệ điều hành: {Constants.TargetPlatform}");
        L("");
        if (Context.IsWorldReady)
        {
            L($"Vai trò: {(Context.IsMainPlayer ? "host" : "farmhand")}, nhiều người: {Context.IsMultiplayer}");
            try { L($"Ví: {(Game1.player.team.useSeparateWallets.Value ? "riêng" : "chung")}"); } catch { }
            L($"Số người đang online: {Game1.getOnlineFarmers().Count()}");
            foreach (var f in Game1.getOnlineFarmers())
                L($"  - {f.Name} (id {f.UniqueMultiplayerID}){(f.IsMainPlayer ? " [host]" : "")}");
            L($"Ngày trong game: năm {Game1.year}, {Game1.currentSeason} ngày {Game1.dayOfMonth}, giờ {Game1.timeOfDay}");
        }
        else L("Chưa vào ván chơi lúc tạo báo cáo.");
        L("");
        L("Mod đang cài (SMAPI) trên máy này:");
        foreach (var m in Helper.ModRegistry.GetAll().OrderBy(m => m.Manifest.Name))
            L($"  - {m.Manifest.Name} {m.Manifest.Version} ({m.Manifest.UniqueID})");
        L("");
        L("Mod của người chơi khác (host thấy qua SMAPI):");
        if (_peers.Count == 0) L("  (không có dữ liệu)");
        foreach (var p in _peers.Values)
        {
            string name = Game1.getFarmer(p.Id)?.Name ?? p.Id.ToString();
            L($"  {name}: " + (p.HasSmapi ? $"{p.Mods.Count} mod" : "không có SMAPI"));
            foreach (var m in p.Mods) L($"    - {m.Name} {m.Version} ({m.Id})");
        }
        L("");
        L($"Lỗi đã bắt trong phiên: {_errors.Count + _engine.EngineErrors.Count}");
        foreach (var (step, (count, last)) in _errors) L($"  - {step}: {count} lần, gần nhất: {last}");
        foreach (var kv in _engine.EngineErrors) L($"  - lõi {kv.Key}: {kv.Value.count} lần, gần nhất: {kv.Value.last}");
        return sb.ToString();
    }
}
