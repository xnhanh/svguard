using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Ảnh chụp số Óc chó vàng và dấu vết của đội (netWorldState + team), do lớp mod đọc từ host.</summary>
public sealed class WalnutSample
{
    public long Tick { get; init; }
    public int GameDay { get; init; }
    /// <summary>GoldenWalnutsFound: tổng đã tìm thấy từ đầu ván (chỉ tăng).</summary>
    public int Found { get; init; }
    /// <summary>GoldenWalnuts: số đang có để tiêu. Tiêu (cửa hàng Qi, chim vẹt) làm giảm số này, không phải gian lận.</summary>
    public int Balance { get; init; }
    /// <summary>Đã mua Golden Parrot bằng vàng: game đặt thẳng số tìm thấy = 130.</summary>
    public bool ParrotActivated { get; init; }
    /// <summary>GoldenCoconutCracked: đập Golden Coconut lần đầu ra một quả.</summary>
    public bool CoconutCracked { get; init; }
    /// <summary>Các khóa trong team.collectedNutTracker.</summary>
    public IReadOnlyCollection<string> TrackerKeys { get; init; } = Array.Empty<string>();
    /// <summary>Số mục trong netWorldState.FoundBuriedNuts.</summary>
    public int BuriedCount { get; init; }
    /// <summary>team.limitedNutDrops: khóa → số quả đã rơi.</summary>
    public IReadOnlyDictionary<string, int> LimitedDrops { get; init; } = new Dictionary<string, int>();
}

public sealed class WalnutAlert
{
    public string Kind { get; init; } = "";
    public string Summary { get; init; } = "";
    public string Explanation { get; init; } = "";
}

/// <summary>
/// Theo dõi Óc chó vàng của cả đội. Là số chung nên chỉ cảnh báo host, không cộng điểm cho ai (không biết ai nhặt).
/// Ba kiểm tra: (1) tổng vượt mức tối đa; (2) số đang có tăng mà số tìm thấy không tăng (tiêu rồi không thể "hoàn lại");
/// (3) số tìm thấy tăng nhiều hơn dấu vết trong game giải thích được (khóa thu thập, quả rơi có giới hạn).
/// </summary>
public sealed class WalnutMonitor
{
    private readonly GuardOptions _o;
    private WalnutSample? _prev;
    private int _reportedExcess;
    private long _excessSince = -1;
    private int _spentFloor;
    private long _spentSince = -1;
    private int _maxAlerted;

    public WalnutMonitor(GuardOptions options) => _o = options;

    /// <summary>Số quả tối đa dấu vết trong game giải thích được cho tới lúc này, kèm phần cho phép không dấu vết.</summary>
    public int Explained(WalnutSample s)
    {
        var limited = s.LimitedDrops;
        int total = 0;
        foreach (var key in s.TrackerKeys)
        {
            if (limited.ContainsKey(key)) continue; // khóa vừa ở tracker vừa ở quả rơi có giới hạn: chỉ tính một lần
            total += _o.WalnutKeyWeights.TryGetValue(key, out var w) ? w : 1;
        }
        foreach (var v in limited.Values) total += Math.Min(Math.Max(v, 0), 9999);
        int trackerBuried = s.TrackerKeys.Count(k => k.StartsWith("Buried_", StringComparison.Ordinal));
        total += Math.Max(0, s.BuriedCount - trackerBuried);
        if (s.CoconutCracked) total += 1;
        return total + _o.WalnutKeylessAllowance;
    }

    public List<WalnutAlert> Observe(WalnutSample s)
    {
        var alerts = new List<WalnutAlert>();
        var prev = _prev;
        _prev = s;

        if (prev == null || s.Found < prev.Found || s.ParrotActivated != prev.ParrotActivated)
        {
            // Lần đầu, hoặc game vừa tính lại / mua Golden Parrot: lấy làm mốc mới, không so với trước đó.
            Rebase(s);
            return alerts;
        }
        if (s.ParrotActivated) { Rebase(s); return alerts; } // sau khi mua Parrot mọi dấu vết đã được game điền sẵn (9999)

        // (1) Vượt mức tối đa
        if (s.Found > _o.WalnutMaxFound && s.Found > _maxAlerted)
        {
            _maxAlerted = s.Found;
            alerts.Add(new WalnutAlert
            {
                Kind = "walnut-max",
                Summary = Loc.T($"Óc chó vàng của đội đã tìm thấy {s.Found}, vượt mức tối đa hợp lệ {_o.WalnutMaxFound}", $"Team Golden Walnuts found: {s.Found}, above the valid maximum of {_o.WalnutMaxFound}"),
                Explanation = Loc.T($"Game dừng cộng khi tìm thấy ≥ 130 và chồng cuối nhiều nhất 6 quả, nên tối đa là {_o.WalnutMaxFound}. " +
                              "Số chung của đội: mod không xác định được ai làm (host hay farmhand).",
                              $"The game stops counting at 130 or more found with at most 6 in the last stack, so the maximum is {_o.WalnutMaxFound}. " +
                              "This is a team-wide number: the mod can't tell who did it (host or farmhand)."),
            });
        }

        // (2) Số đang có tăng mà số tìm thấy không tăng: số đã tiêu (tìm thấy - đang có) chỉ có thể tăng
        int spent = s.Found - s.Balance;
        if (spent >= _spentFloor) { _spentFloor = spent; _spentSince = -1; }
        else if (_spentSince < 0) _spentSince = s.Tick;
        else if (s.Tick - _spentSince >= _o.WalnutGraceTicks)
        {
            int added = _spentFloor - spent;
            _spentFloor = spent; _spentSince = -1;
            alerts.Add(new WalnutAlert
            {
                Kind = "walnut-balance",
                Summary = Loc.T($"Óc chó vàng đang có của đội tăng {added} mà số tìm thấy không tăng", $"Team Golden Walnuts in hand rose by {added} while the found count didn't"),
                Explanation = Loc.T($"Số đang có {s.Balance}, số tìm thấy {s.Found}: số đã tiêu giảm {added}, điều game không làm. " +
                              "Số chung của đội: mod không xác định được ai làm.",
                              $"In hand {s.Balance}, found {s.Found}: the spent count dropped by {added}, which the game never does. " +
                              "This is a team-wide number: the mod can't tell who did it."),
            });
        }

        // (3) Số tìm thấy vượt dấu vết giải thích được
        int excess = Math.Max(0, s.Found - Explained(s));
        if (excess < _reportedExcess) _reportedExcess = excess;
        if (excess - _reportedExcess > _o.WalnutSlack)
        {
            if (_excessSince < 0) _excessSince = s.Tick;
            else if (s.Tick - _excessSince >= _o.WalnutGraceTicks)
            {
                int extra = excess - _reportedExcess;
                _reportedExcess = excess; _excessSince = -1;
                alerts.Add(new WalnutAlert
                {
                    Kind = "walnut-trace",
                    Summary = Loc.T($"Óc chó vàng của đội tăng thêm khoảng {extra} mà không có dấu vết trong game", $"Team Golden Walnuts rose by about {extra} with no trace in the game"),
                    Explanation = Loc.T($"Số tìm thấy {s.Found}, dấu vết giải thích được tối đa {Explained(s)} (khóa thu thập, quả rơi có giới hạn, " +
                                  $"cộng {_o.WalnutKeylessAllowance} quả cho nguồn không có dấu vết). Vượt thêm {extra} sau {_o.WalnutGraceTicks} tick chờ. " +
                                  "Số chung của đội: mod không xác định được ai làm. Có thể là nguồn Óc chó mod chưa biết, kiểm tra trước khi kết luận.",
                                  $"Found {s.Found}, the traces explain at most {Explained(s)} (collection locks, limited drops, " +
                                  $"plus {_o.WalnutKeylessAllowance} for sources with no trace). Over by {extra} after {_o.WalnutGraceTicks} ticks of waiting. " +
                                  "This is a team-wide number: the mod can't tell who did it. It may be a Golden Walnut source from a mod that isn't known, so check before concluding."),
                });
            }
        }
        else _excessSince = -1;
        return alerts;
    }

    private void Rebase(WalnutSample s)
    {
        _reportedExcess = Math.Max(0, s.Found - Explained(s)); // phần vượt sẵn có (save cũ, bảng chưa đủ) không bị báo lại
        _excessSince = -1;
        _spentFloor = s.Found - s.Balance;
        _spentSince = -1;
        _maxAlerted = Math.Max(_maxAlerted, s.Found > _o.WalnutMaxFound ? s.Found : 0);
    }
}
