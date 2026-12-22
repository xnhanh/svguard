using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace StardewValleyGuard.Core;

/// <summary>
/// Che thông tin riêng tư trong file báo lỗi (<c>svguard report</c>) trước khi người dùng gửi đi: đường dẫn trên máy (ổ đĩa, thư mục người dùng,
/// thư mục game và mod), tên máy và địa chỉ email. Tên nhân vật và ID người chơi trong game được giữ nguyên để tái hiện lỗi.
/// </summary>
public static class ReportRedactor
{
    private static readonly Regex DriveRx = new(@"\b[A-Za-z]:[\\/][^\s""'<>|*?]*", RegexOptions.Compiled);
    private static readonly Regex UnixHomeRx = new(@"/(?:Users|home)/[^/\s""']+", RegexOptions.Compiled);
    private static readonly Regex EmailRx = new(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)+", RegexOptions.Compiled);

    /// <param name="knownPaths">Các đường dẫn cụ thể trên máy này và nhãn thay thế (ví dụ thư mục game → "&lt;game&gt;"); dài nhất được thay trước.</param>
    /// <param name="machineName">Tên máy (bỏ qua nếu ngắn hơn 3 ký tự).</param>
    public static string Redact(string text, IEnumerable<(string Path, string Label)>? knownPaths = null, string? machineName = null)
    {
        if (string.IsNullOrEmpty(text)) return text;

        foreach (var (path, label) in (knownPaths ?? Enumerable.Empty<(string, string)>())
                     .Where(k => !string.IsNullOrWhiteSpace(k.Path) && k.Path.Length >= 3)
                     .OrderByDescending(k => k.Path.Length))
        {
            string p = path.TrimEnd('\\', '/');
            foreach (var variant in new[] { p, p.Replace("\\", "\\\\"), p.Replace('\\', '/') }.Distinct())
                text = Replace(text, variant, label);
        }

        text = DriveRx.Replace(text, "<path>");
        text = UnixHomeRx.Replace(text, "/<home>");
        text = EmailRx.Replace(text, "<email>");

        if (!string.IsNullOrWhiteSpace(machineName) && machineName.Length >= 3)
            text = Regex.Replace(text, @"\b" + Regex.Escape(machineName) + @"\b", "<machine>", RegexOptions.IgnoreCase);
        return text;
    }

    private static string Replace(string text, string find, string with) =>
        Regex.Replace(text, Regex.Escape(find), with.Replace("$", "$$"), RegexOptions.IgnoreCase);

    /// <summary>Chọn các file log gần nhất (tên dạng guard-YYYYMMDD.log, sắp theo tên) để đưa vào báo cáo.</summary>
    public static List<string> PickRecentLogs(IEnumerable<string> fileNames, int count) =>
        fileNames.Where(n => Regex.IsMatch(System.IO.Path.GetFileName(n), @"^guard-\d{8}\.log$"))
                 .OrderByDescending(n => System.IO.Path.GetFileName(n), StringComparer.Ordinal)
                 .Take(Math.Max(0, count)).ToList();
}
