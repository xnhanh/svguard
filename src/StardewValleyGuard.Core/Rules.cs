using System;
using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>Một thay đổi của farmhand mà sổ cái không ghép được với nguồn hợp lệ nào.</summary>
public abstract class UnmatchedEvent
{
    public long FarmerId { get; init; }
    public string FarmerName { get; init; } = "";
    public long Tick { get; init; }
    public int GameDay { get; init; }
    public int TimeOfDay { get; init; }
    /// <summary>Mô tả các nguồn đã thử ghép và còn lại bao nhiêu, dùng cho phần giải thích.</summary>
    public string SourcesTried { get; init; } = "";
}

public sealed class UnmatchedMoney : UnmatchedEvent
{
    public int Gold { get; init; }
}

public sealed class UnmatchedItem : UnmatchedEvent
{
    public string ItemId { get; init; } = "";
    public string ItemName { get; init; } = "";
    public int Count { get; init; }
    public double UnitValue { get; init; }
    public int Category { get; init; }
    public string Location { get; init; } = "";
    public LocationKind Kind { get; init; } = LocationKind.Unknown;
}

public sealed class UnmatchedQiGems : UnmatchedEvent
{
    public int Count { get; init; }
    public string Location { get; init; } = "";
}

/// <summary>
/// Một luật độc lập: nhận sự kiện chưa ghép được nguồn, trả về điểm nghi ngờ kèm lý do, hoặc null nếu bỏ qua.
/// Cộng đồng thêm luật mới bằng cách viết một lớp cài đặt interface này.
/// </summary>
public interface IRule
{
    string Id { get; }
    Finding? Evaluate(UnmatchedEvent ev);
}

/// <summary>Tiền tăng mà không có đồ nào mất đi hay tiền giao hàng tương ứng.</summary>
public sealed class MoneyCreationRule : IRule
{
    private readonly GuardOptions _o;
    public MoneyCreationRule(GuardOptions options) => _o = options;
    public string Id => "tao-tien";

    public Finding? Evaluate(UnmatchedEvent ev)
    {
        if (ev is not UnmatchedMoney m || m.Gold <= 0) return null;
        double points = m.Gold / _o.MoneyGoldPerPoint;
        return new Finding
        {
            RuleId = Id,
            FarmerId = m.FarmerId,
            FarmerName = m.FarmerName,
            Tick = m.Tick,
            GameDay = m.GameDay,
            TimeOfDay = m.TimeOfDay,
            Points = points,
            Revert = RevertAction.Money(m.Gold),
            Summary = Loc.T($"{m.FarmerName}: tiền +{Messages.Gold(m.Gold)} không rõ nguồn", $"{m.FarmerName}: +{Messages.Gold(m.Gold)} money with no known source"),
            Explanation = Loc.T(
                $"Lúc {Messages.Time(m.TimeOfDay)} (ngày chơi thứ {m.GameDay}), tiền của {m.FarmerName} tăng {Messages.Gold(m.Gold)} " +
                $"nhưng không ghép được với đồ vừa bán hay tiền giao hàng cuối ngày. {m.SourcesTried} " +
                $"Điểm: {Messages.Gold(m.Gold)} / {_o.MoneyGoldPerPoint:0} = {points:0.0}.",
                $"At {Messages.Time(m.TimeOfDay)} (game day {m.GameDay}), {m.FarmerName}'s money rose by {Messages.Gold(m.Gold)} " +
                $"but it can't be matched to items just sold or end-of-day shipping money. {m.SourcesTried} " +
                $"Points: {Messages.Gold(m.Gold)} / {_o.MoneyGoldPerPoint:0} = {points:0.0}.")
        };
    }
}

/// <summary>Đồ xuất hiện trong túi mà không lấy từ rương, đồ rơi, mua hay đổi từ đồ khác.</summary>
public sealed class ItemCreationRule : IRule
{
    // Loại đồ kiếm được ngẫu nhiên khi chơi bình thường: luật cho phép theo kỳ vọng, không bắt từng lần.
    private readonly GuardOptions _o;
    public ItemCreationRule(GuardOptions options) => _o = options;
    public string Id => "tao-do";

    public Finding? Evaluate(UnmatchedEvent ev)
    {
        if (ev is not UnmatchedItem it || it.Count <= 0) return null;

        double unit = Math.Max(it.UnitValue, _o.ItemMinUnitValue);
        double weight;
        string weightNote;
        if (_o.ItemWeightOverrides.TryGetValue(it.ItemId, out var w))
        {
            weight = w;
            weightNote = Loc.T($"hệ số riêng {w:0.##}", $"custom weight {w:0.##}");
        }
        else if (ItemCategories.IsMineral(it.Category) && it.UnitValue >= _o.MineralFullWeightMinUnitValue)
        {
            weight = 1.0;
            weightNote = Loc.T($"khoáng sản/đá quý giá trị cao (từ {_o.MineralFullWeightMinUnitValue:0}g mỗi món): hệ số 1", $"high-value mineral/gem (from {_o.MineralFullWeightMinUnitValue:0}g each): weight 1");
        }
        else if (ItemCategories.IsCommon(it.Category)
                 && (!_o.GatherAllowanceByLocation || ItemCategories.CanGatherAt(it.Category, it.Kind)))
        {
            int burst = Math.Min(it.Count, _o.CommonBurstCount);
            int excess = it.Count - burst;
            double weighted = burst * _o.CommonItemWeight + excess;
            weight = weighted / it.Count;
            weightNote = Loc.T($"đồ kiếm được khi chơi: {burst} món đầu hệ số {_o.CommonItemWeight:0.##}, phần vượt {excess} món hệ số 1", $"item gathered while playing: first {burst} weight {_o.CommonItemWeight:0.##}, the other {excess} weight 1");
        }
        else
        {
            weight = 1.0;
            weightNote = ItemCategories.IsCommon(it.Category) && _o.GatherAllowanceByLocation ? Loc.T($"hệ số 1: loại đồ này không kiếm được ở loại địa điểm {it.Kind}", $"weight 1: this kind of item can't be gathered at a {it.Kind} location") : Loc.T("hệ số 1", "weight 1");
        }

        double value = unit * it.Count;
        double points = value * weight / _o.ItemGoldPerPoint;
        return new Finding
        {
            RuleId = Id,
            FarmerId = it.FarmerId,
            FarmerName = it.FarmerName,
            Tick = it.Tick,
            GameDay = it.GameDay,
            TimeOfDay = it.TimeOfDay,
            Points = points,
            Revert = RevertAction.Item(it.ItemId, it.Count),
            Summary = Loc.T($"{it.FarmerName}: +{it.Count} {it.ItemName} không rõ nguồn", $"{it.FarmerName}: +{it.Count} {it.ItemName} with no known source"),
            Explanation = Loc.T(
                $"Lúc {Messages.Time(it.TimeOfDay)} (ngày chơi thứ {it.GameDay}), túi của {it.FarmerName} tăng {it.Count} {it.ItemName} ({it.ItemId}) " +
                $"tại {it.Location}, nhưng không ghép được với rương, đồ rơi, tiền vừa tiêu hay đồ vừa mất. {it.SourcesTried} " +
                $"Điểm: giá trị {value:0} × ({weightNote}) / {_o.ItemGoldPerPoint:0} = {points:0.0}.",
                $"At {Messages.Time(it.TimeOfDay)} (game day {it.GameDay}), {it.FarmerName}'s inventory rose by {it.Count} {it.ItemName} ({it.ItemId}) " +
                $"at {it.Location}, but it can't be matched to a chest, a drop, money just spent or items just lost. {it.SourcesTried} " +
                $"Points: value {value:0} × ({weightNote}) / {_o.ItemGoldPerPoint:0} = {points:0.0}.")
        };
    }
}

/// <summary>Đá quý của Qi tăng mà không có nguồn hợp lệ nào (xong đơn Qi, nhặt đồ rơi, sự kiện đội). Giảm (tiêu ở cửa hàng Qi) không bao giờ được xét.</summary>
public sealed class QiGemCreationRule : IRule
{
    private readonly GuardOptions _o;
    public QiGemCreationRule(GuardOptions options) => _o = options;
    public string Id => "tao-da-quy-qi";

    public Finding? Evaluate(UnmatchedEvent ev)
    {
        if (ev is not UnmatchedQiGems g || g.Count <= 0) return null;
        double points = g.Count * _o.QiGemPointsPerGem;
        return new Finding
        {
            RuleId = Id,
            FarmerId = g.FarmerId,
            FarmerName = g.FarmerName,
            Tick = g.Tick,
            GameDay = g.GameDay,
            TimeOfDay = g.TimeOfDay,
            Points = points,
            Revert = RevertAction.QiGems(g.Count),
            Summary = Loc.T($"{g.FarmerName}: Đá quý của Qi +{g.Count} không rõ nguồn", $"{g.FarmerName}: +{g.Count} Qi Gems with no known source"),
            Explanation = Loc.T(
                $"Lúc {Messages.Time(g.TimeOfDay)} (ngày chơi thứ {g.GameDay}), Đá quý của Qi của {g.FarmerName} tăng {g.Count} tại {g.Location}, " +
                $"nhưng không ghép được với phần thưởng đơn đặt hàng đặc biệt của Qi, sự kiện nhận Đá quý của đội, " +
                $"Đá quý rơi/rương vừa biến mất ở địa điểm đó hay hạn mức nhặt nhỏ. {g.SourcesTried} " +
                $"Điểm: {g.Count} × {_o.QiGemPointsPerGem:0.##} = {points:0.0}.",
                $"At {Messages.Time(g.TimeOfDay)} (game day {g.GameDay}), {g.FarmerName}'s Qi Gems rose by {g.Count} at {g.Location}, " +
                $"but it can't be matched to a special Qi order reward, a team Qi Gem event, " +
                $"Qi Gems that just disappeared from a drop or chest at that location, or the small pickup allowance. {g.SourcesTried} " +
                $"Points: {g.Count} × {_o.QiGemPointsPerGem:0.##} = {points:0.0}.")
        };
    }
}
