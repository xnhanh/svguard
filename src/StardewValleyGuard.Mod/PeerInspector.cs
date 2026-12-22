using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>Thông tin SMAPI của một người chơi đang kết nối, host đọc được qua IMultiplayerPeer.</summary>
internal sealed class PeerInfo
{
    public long Id;
    public bool HasSmapi;
    public string GameVersion = "";
    public List<PeerMod> Mods = new();
    public List<PeerMod> Suspect = new();

    public List<string> Lines()
    {
        var l = new List<string>();
        if (!HasSmapi) { l.Add("Không có SMAPI: host không thấy được người này cài mod gì."); return l; }
        l.Add($"{Mods.Count} mod" + (GameVersion.Length > 0 ? $", game {GameVersion}" : "") + ".");
        foreach (var m in Suspect) l.Add($"Đáng chú ý: {m.Name} ({m.Id ?? "không có ID"}) {m.Version}");
        return l;
    }
}

/// <summary>Đọc danh sách mod của người chơi (host) và đánh dấu mod có vẻ là công cụ cheat. Chỉ cảnh báo, không cộng điểm.</summary>
internal static class PeerInspector
{
    public static PeerInfo Inspect(IMultiplayerPeer peer, ModConfig config)
    {
        var info = new PeerInfo { Id = peer.PlayerID, HasSmapi = peer.HasSmapi, GameVersion = peer.GameVersion?.ToString() ?? "" };
        if (!peer.HasSmapi) return info;
        info.Mods = peer.Mods.Select(m => new PeerMod(m.ID, m.Name, m.Version?.ToString() ?? "")).ToList();
        info.Suspect = ModSuspicion.Find(info.Mods, config.SuspectModIds, config.SuspectModNameParts);
        return info;
    }
}
