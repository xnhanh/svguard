using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>
/// Logic quyết định của các hình phạt tự nhiên lên đồ của người cheat (máy chậm hơn, cây không lớn, vật nuôi kém hơn). Không biết game: lớp mod
/// đọc và ghi các trường của game theo kết quả ở đây. Chỉ đồ có chủ xác định được mới bị đụng.
/// </summary>
public sealed class MachineSlowdown
{
    private readonly Dictionary<string, int> _last = new();
    private readonly HashSet<string> _seen = new();

    /// <summary>
    /// Báo số phút còn lại của một máy do người bị phạt đặt. Trả về số phút cần cộng thêm: chỉ khi máy bắt đầu một lượt mới (số phút tăng so với lần chụp trước;
    /// số phút chỉ giảm dần trong lúc chạy). Máy thấy lần đầu giữa chừng thì chỉ làm mốc. Số phút đã cộng thêm được ghi vào mốc để không cộng lặp.
    /// </summary>
    public int Observe(string key, int minutes, int percent)
    {
        _seen.Add(key);
        int extra = 0;
        if (_last.TryGetValue(key, out var last) && minutes > last && percent > 0)
            extra = (int)Math.Ceiling(minutes * percent / 100.0);
        _last[key] = minutes + extra;
        return extra;
    }

    /// <summary>Hết một lượt quét: bỏ các máy không còn thấy (đã bị dỡ hay chủ hết bị phạt).</summary>
    public void EndPass()
    {
        foreach (var k in _last.Keys.Where(k => !_seen.Contains(k)).ToList()) _last.Remove(k);
        _seen.Clear();
    }
}

public static class WorldPenaltyRules
{
    /// <summary>Cây có bị lỡ một đêm không lớn không (như quên tưới).</summary>
    public static bool CropSkipsGrowth(Random rng, int percent) => percent > 0 && rng.Next(100) < Math.Clamp(percent, 0, 100);

    /// <summary>Tâm trạng và tình cảm mới của một con vật bị phạt (không xuống dưới 0).</summary>
    public static (int happiness, int friendship) HurtAnimal(int happiness, int friendship, int points) =>
        (Math.Max(0, happiness - Math.Max(0, points)), Math.Max(0, friendship - Math.Max(0, points)));
}
