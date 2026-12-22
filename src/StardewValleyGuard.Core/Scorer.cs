using System;
using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>
/// Điểm nghi ngờ theo từng người: giảm dần theo thời gian (nửa đời), đồng thời cộng dồn theo ngày game.
/// Không có ngưỡng cho từng lần riêng lẻ, nên chia nhỏ không qua được.
/// </summary>
public sealed class Scorer
{
    private sealed class State
    {
        public double Score;
        public long LastTick;
        public double DayScore;
        public int Day = -1;
        public ScoreLevel Notified = ScoreLevel.None;
        public readonly List<Finding> Recent = new();
    }

    private readonly GuardOptions _o;
    private readonly Dictionary<long, State> _states = new();
    private const int MaxRecent = 50;

    public Scorer(GuardOptions options) => _o = options;

    private double HalfLifeTicks => Math.Max(1, _o.HalfLifeSeconds * 60.0);

    private void Decay(State s, long now, int day)
    {
        if (now > s.LastTick)
        {
            s.Score *= Math.Pow(0.5, (now - s.LastTick) / HalfLifeTicks);
            s.LastTick = now;
        }
        if (day != s.Day)
        {
            s.Day = day;
            s.DayScore = 0;
        }
    }

    /// <summary>Cộng điểm. Trả về mức mới nếu vừa tăng lên cao hơn mức đã báo, ngược lại null.</summary>
    public ScoreLevel? Add(Finding f)
    {
        if (!_states.TryGetValue(f.FarmerId, out var s)) _states[f.FarmerId] = s = new State { LastTick = f.Tick };
        Decay(s, f.Tick, f.GameDay);
        s.Score += f.Points;
        s.DayScore += f.Points;
        s.Recent.Add(f);
        if (s.Recent.Count > MaxRecent) s.Recent.RemoveAt(0);

        var level = LevelOf(s);
        if (level > s.Notified)
        {
            s.Notified = level;
            return level;
        }
        return null;
    }

    /// <summary>Cập nhật suy giảm; hạ mức đã báo khi điểm đã xuống, để lần tăng sau báo lại.</summary>
    public void Refresh(long now, int day)
    {
        foreach (var s in _states.Values)
        {
            Decay(s, now, day);
            var level = LevelOf(s);
            if (level < s.Notified) s.Notified = level;
        }
    }

    public double GetScore(long farmerId, long now, int day)
    {
        if (!_states.TryGetValue(farmerId, out var s)) return 0;
        Decay(s, now, day);
        return s.Score;
    }

    public ScoreLevel GetLevel(long farmerId, long now, int day)
    {
        if (!_states.TryGetValue(farmerId, out var s)) return ScoreLevel.None;
        Decay(s, now, day);
        return LevelOf(s);
    }

    public IReadOnlyList<Finding> GetRecent(long farmerId) =>
        _states.TryGetValue(farmerId, out var s) ? s.Recent : Array.Empty<Finding>();

    /// <summary>Cộng hoặc trừ điểm trực tiếp (hoàn tác khi phạt nhầm). Điểm không xuống dưới 0.</summary>
    public void Adjust(long farmerId, double delta, long now, int day)
    {
        if (!_states.TryGetValue(farmerId, out var s)) return;
        Decay(s, now, day);
        s.Score = Math.Max(0, s.Score + delta);
        s.DayScore = Math.Max(0, s.DayScore + delta);
        var level = LevelOf(s);
        if (level < s.Notified) s.Notified = level;
    }

    public void Reset(long farmerId) => _states.Remove(farmerId);

    private ScoreLevel LevelOf(State s)
    {
        var a = Classify(s.Score, 1.0);
        var b = Classify(s.DayScore, _o.DayScoreFactor);
        return a > b ? a : b;
    }

    private ScoreLevel Classify(double score, double factor)
    {
        if (score >= _o.VeryHighThreshold * factor) return ScoreLevel.VeryHigh;
        if (score >= _o.HighThreshold * factor) return ScoreLevel.High;
        if (score >= _o.MediumThreshold * factor) return ScoreLevel.Medium;
        if (score >= _o.LowThreshold * factor) return ScoreLevel.Low;
        return ScoreLevel.None;
    }
}
