using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Phần thưởng đính kèm trong một lá thư: tiền và các món có thể nhận (đã chuẩn hóa thành id có tiền tố loại).</summary>
public sealed class MailReward
{
    /// <summary>Tiền tối đa có thể nhận (thư ghi khoảng ngẫu nhiên thì lấy cận trên).</summary>
    public int Gold { get; init; }
    /// <summary>Các món có thể nhận. Thư có nhiều lựa chọn ngẫu nhiên thì liệt kê hết: mỗi lần chỉ nhận một món.</summary>
    public IReadOnlyList<(string Id, int Count)> Items { get; init; } = Array.Empty<(string, int)>();
    public bool IsEmpty => Gold <= 0 && Items.Count == 0;
}

/// <summary>
/// Đọc lệnh <c>%item ... %%</c> trong nội dung thư (cùng cú pháp với <c>LetterViewerMenu.HandleItemCommand</c> của game 1.6.15):
/// id, object, money, tools, bigobject, furniture. Các lệnh khác (công thức, chủ đề trò chuyện) không đem lại đồ hay tiền.
/// </summary>
public static class MailRewards
{
    private static readonly Dictionary<string, string> ToolIds = new()
    {
        ["Axe"] = "(T)Axe", ["Hoe"] = "(T)Hoe", ["Pickaxe"] = "(T)Pickaxe", ["Can"] = "(T)WateringCan", ["Scythe"] = "(W)47",
    };

    public static MailReward Parse(string? mailText)
    {
        var items = new List<(string, int)>();
        int gold = 0;
        if (string.IsNullOrEmpty(mailText)) return new MailReward();

        int start = 0;
        while (true)
        {
            int begin = mailText.IndexOf("%item", start, StringComparison.Ordinal);
            if (begin < 0) break;
            int end = mailText.IndexOf("%%", begin, StringComparison.Ordinal);
            if (end < 0) break;
            string body = mailText.Substring(begin + "%item".Length, end - begin - "%item".Length).Trim();
            start = end + 2;

            var tokens = body.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) continue;
            string kind = tokens[0].ToLowerInvariant();
            var args = tokens.Skip(1).ToArray();

            switch (kind)
            {
                case "id":
                case "object":
                    if (args.Length == 1 && kind == "id") items.Add((Qualify(args[0], "(O)"), 1));
                    else
                        for (int i = 0; i + 1 < args.Length; i += 2)
                            if (int.TryParse(args[i + 1], out int n) && n > 0) items.Add((Qualify(args[i], "(O)"), n));
                    break;
                case "money":
                    if (args.Length >= 1 && int.TryParse(args[^1], out int max) && max > 0) gold += max;
                    break;
                case "tools":
                    foreach (var a in args) if (ToolIds.TryGetValue(a, out var tid)) items.Add((tid, 1));
                    break;
                case "bigobject":
                    foreach (var a in args) items.Add((Qualify(a, "(BC)"), 1));
                    break;
                case "furniture":
                    foreach (var a in args) items.Add((Qualify(a, "(F)"), 1));
                    break;
            }
        }
        return new MailReward { Gold = gold, Items = items };
    }

    /// <summary>Id đã có tiền tố loại như "(O)74" thì giữ nguyên, chưa có thì thêm tiền tố mặc định.</summary>
    public static string Qualify(string id, string defaultPrefix) => id.StartsWith('(') ? id : defaultPrefix + id;
}
