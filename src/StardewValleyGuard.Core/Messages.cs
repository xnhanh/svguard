using System.Globalization;

namespace StardewValleyGuard.Core;

/// <summary>Mọi chuỗi hiển thị cho host nằm ở đây để sau này dễ dịch.</summary>
public static class Messages
{
    public static string Gold(long g) => g.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.') + "g";

    public static string Time(int timeOfDay)
    {
        int t = timeOfDay % 2400;
        return $"{t / 100:00}:{t % 100:00}";
    }

    public static string LevelName(ScoreLevel level) => level switch
    {
        ScoreLevel.Low => Loc.T("thấp", "low"),
        ScoreLevel.Medium => Loc.T("trung bình", "medium"),
        ScoreLevel.High => Loc.T("cao", "high"),
        ScoreLevel.VeryHigh => Loc.T("rất cao", "very high"),
        _ => Loc.T("không", "none"),
    };
}
