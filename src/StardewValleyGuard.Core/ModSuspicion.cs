using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Một mod trong danh sách SMAPI của người chơi (ID có thể thiếu với mod cũ).</summary>
public sealed record PeerMod(string? Id, string Name, string Version);

/// <summary>
/// Nhận ra mod có vẻ là công cụ cheat trong danh sách mod của người chơi. Chỉ để cảnh báo host: có mod cheat không có nghĩa
/// là đang gian lận (có người cài cho ván một mình), và không có SMAPI hay đổi ID thì không thấy được gì.
/// </summary>
public static class ModSuspicion
{
    public static readonly string[] DefaultIds = { "CJBok.CheatsMenu", "CJBok.ItemSpawner", "Pathoschild.DebugMode" };
    public static readonly string[] DefaultNameParts = { "cheat", "item spawner", "debug mode", "god mode" };

    public static List<PeerMod> Find(IEnumerable<PeerMod> mods, IEnumerable<string> ids, IEnumerable<string> nameParts)
    {
        var idSet = ids.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        var parts = nameParts.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        return mods.Where(m =>
            (m.Id != null && idSet.Any(i => string.Equals(i, m.Id, StringComparison.OrdinalIgnoreCase))) ||
            parts.Any(p => m.Name.Contains(p, StringComparison.OrdinalIgnoreCase)) ||
            (m.Id != null && parts.Any(p => m.Id.Contains(p.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))))
            .ToList();
    }
}
