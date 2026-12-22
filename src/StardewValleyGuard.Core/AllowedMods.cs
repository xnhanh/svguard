using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>
/// Nhóm luật để host chọn khi cho phép một mod. Mỗi nhóm là một hay nhiều mã luật (<see cref="Finding.RuleId"/>). "all" là mọi luật.
/// Tên không phải nhóm thì coi là mã luật trực tiếp (ví dụ "tao-tien").
/// </summary>
public static class RuleGroups
{
    public static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["di-chuyen"] = new[] { "di-chuyen" },
        ["cay"] = new[] { "cay-lon-nhanh", "tuoi-nuoc" },
        ["tien"] = new[] { "tao-tien" },
        ["do"] = new[] { "tao-do", "iridium" },
        ["da-quy-qi"] = new[] { "tao-da-quy-qi" },
        ["nang-luong"] = new[] { "nang-luong" },
        ["than-thiet"] = new[] { "than-thiet" },
        ["cong-cu"] = new[] { "nang-cap-cong-cu" },
        ["ky-nang"] = new[] { "ky-nang", "nghe-sai" },
        ["may"] = new[] { "may-nhanh" },
        ["tui-do"] = new[] { "tui-do" },
        ["vat-nuoi"] = new[] { "vat-nuoi" },
        ["xay-dung"] = new[] { "xay-nhanh", "nang-nha" },
    };

    public const string All = "all";

    /// <summary>Đổi danh sách nhóm hay mã luật thành tập mã luật cần bỏ qua.</summary>
    public static HashSet<string> Resolve(IEnumerable<string> names)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in names)
        {
            string n = raw.Trim();
            if (n.Length == 0) continue;
            if (n.Equals(All, StringComparison.OrdinalIgnoreCase)) { foreach (var g in Groups.Values) foreach (var r in g) set.Add(r); continue; }
            if (Groups.TryGetValue(n, out var rules)) foreach (var r in rules) set.Add(r);
            else set.Add(n);
        }
        return set;
    }

    /// <summary>
    /// Các luật cần bỏ qua cho một người, theo danh sách mod họ cài và danh sách mod được phép của host. Người có mod đáng ngờ (công cụ cheat) không được miễn
    /// luật nào, vì cheat có thể đổi mã mod khác để đội lốt.
    /// </summary>
    public static HashSet<string> ExemptRulesFor(IEnumerable<string> peerModIds, IReadOnlyDictionary<string, List<string>> allowed, bool hasSuspectMod)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (hasSuspectMod) return result;
        var ids = new HashSet<string>(peerModIds.Where(s => !string.IsNullOrWhiteSpace(s)), StringComparer.OrdinalIgnoreCase);
        foreach (var (modId, groups) in allowed)
            if (ids.Contains(modId)) result.UnionWith(Resolve(groups));
        return result;
    }
}
