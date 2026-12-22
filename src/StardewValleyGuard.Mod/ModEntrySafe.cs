using System;
using System.Collections.Generic;
using StardewModdingAPI;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Cô lập lỗi: mỗi bước và mỗi người chơi trong vòng chụp chạy trong try/catch riêng, nên một ngoại lệ (dữ liệu lạ của một người, lỗi của một mod khác can thiệp...)
/// không làm dừng phát hiện cho những người còn lại hay những bước còn lại. Lỗi được đếm (xem <c>svguard doctor</c>) và ghi log, lặp lại thì chỉ ghi lần đầu và mỗi 100 lần.
/// </summary>
internal sealed partial class ModEntry
{
    private readonly Dictionary<string, (int count, string last)> _errors = new();

    private void Guard(string step, Action action)
    {
        try { action(); }
        catch (Exception ex) { RecordError(step, ex); }
    }

    private void RecordError(string step, Exception ex)
    {
        var (count, _) = _errors.TryGetValue(step, out var cur) ? cur : (0, "");
        count++;
        _errors[step] = (count, ex.GetType().Name + ": " + ex.Message);
        if (count == 1 || count % 100 == 0)
        {
            Monitor.Log($"Lỗi ở bước \"{step}\" (lần {count}): {ex.Message}. Các bước và người chơi khác vẫn chạy bình thường. Chi tiết: svguard doctor.", LogLevel.Error);
            WriteLog($"ERROR step={step} count={count} {ex.GetType().Name}: {ex.Message}");
            Monitor.Log(ex.ToString(), LogLevel.Trace);
        }
    }
}
