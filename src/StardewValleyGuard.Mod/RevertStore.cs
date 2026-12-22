using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Ghi hàng chờ hủy ngầm ra file (<c>pending-reverts.json</c> trong thư mục mod) để tắt game rồi mở lại vẫn hủy tiếp.
/// Giờ tới hạn lưu theo đồng hồ thật (UTC), vì bộ đếm tick của game về 0 mỗi lần mở: thời gian game đóng cũng tính là đã chờ.
/// Chỉ nhập file của đúng ván đã ghi và còn mới.
/// </summary>
internal sealed class RevertStore
{
    private const string FileName = "pending-reverts.json";

    private sealed class Item
    {
        public long FarmerId { get; set; }
        public string FarmerName { get; set; } = "";
        public string RuleId { get; set; } = "";
        public RevertKind Kind { get; set; }
        public string ItemId { get; set; } = "";
        public int Amount { get; set; }
        public int Skill { get; set; }
        public int ToLevel { get; set; }
        public DateTime DueAtUtc { get; set; }
    }

    private sealed class DebtItem
    {
        public long FarmerId { get; set; }
        public string FarmerName { get; set; } = "";
        public int Amount { get; set; }
        public int Principal { get; set; }
        public int Extra { get; set; }
    }

    private sealed class PoolItem
    {
        public long FarmerId { get; set; }
        public RevertKind Kind { get; set; }
        public string ItemId { get; set; } = "";
        public int Skill { get; set; }
        public int Amount { get; set; }
        public double Points { get; set; }
        public DateTime RecordedAtUtc { get; set; }
    }

    private sealed class PenaltyItem
    {
        public long FarmerId { get; set; }
        public int UntilDay { get; set; }
    }

    private sealed class FileData
    {
        public string SaveId { get; set; } = "";
        public DateTime SavedAtUtc { get; set; }
        public List<Item> Items { get; set; } = new();
        public List<DebtItem> Debts { get; set; } = new();
        public List<PoolItem> Pool { get; set; } = new();
        /// <summary>Hạn phạt lên đồ (máy, cây, vật nuôi) theo ngày game: không phụ thuộc đồng hồ thật nên không hết hạn khi tắt game.</summary>
        public List<PenaltyItem> Penalties { get; set; } = new();
    }

    private readonly IModHelper _helper;
    private readonly IMonitor _monitor;

    public RevertStore(IModHelper helper, IMonitor monitor)
    {
        _helper = helper;
        _monitor = monitor;
    }

    public void Save(GuardEngine engine, string saveId, long nowTick)
    {
        try
        {
            var now = DateTime.UtcNow;
            var data = new FileData
            {
                SaveId = saveId, SavedAtUtc = now,
                Items = engine.ExportPending(nowTick).Select(d => new Item
                {
                    FarmerId = d.FarmerId, FarmerName = d.FarmerName, RuleId = d.RuleId, Kind = d.Kind, ItemId = d.ItemId,
                    Amount = d.Amount, Skill = d.Skill, ToLevel = d.ToLevel, DueAtUtc = now.AddSeconds(d.RemainingTicks / 60.0),
                }).ToList(),
                Debts = engine.ExportDebts().Select(d => new DebtItem { FarmerId = d.FarmerId, FarmerName = d.FarmerName, Amount = d.Amount, Principal = d.Principal, Extra = d.Extra }).ToList(),
                Penalties = engine.ExportPenalties((int)StardewValley.Game1.stats.DaysPlayed).Select(p => new PenaltyItem { FarmerId = p.FarmerId, UntilDay = p.UntilDay }).ToList(),
                Pool = engine.ExportPool(nowTick).Select(p => new PoolItem
                {
                    FarmerId = p.FarmerId, Kind = p.Kind, ItemId = p.ItemId, Skill = p.Skill, Amount = p.Amount, Points = p.Points,
                    RecordedAtUtc = now.AddSeconds(-p.AgeTicks / 60.0),
                }).ToList(),
            };
            _helper.Data.WriteJsonFile(FileName, data);
        }
        catch (Exception ex)
        {
            _monitor.Log($"Không ghi được hàng chờ hủy ngầm: {ex.Message}", LogLevel.Trace);
        }
    }

    /// <summary>Nhập hàng chờ đã ghi cho đúng ván này. Trả về số việc đã nhập.</summary>
    public int Load(GuardEngine engine, string saveId, long nowTick, TimeSpan maxAge)  // ví gom dùng cửa sổ RevertPoolWindowSeconds của engine
    {
        try
        {
            var data = _helper.Data.ReadJsonFile<FileData>(FileName);
            if (data == null || data.SaveId != saveId) return 0;
            // Nợ giữ mãi cho tới khi trả hết hoặc được tha; việc hủy đang chờ thì chỉ nhập nếu file còn mới.
            engine.ImportDebts(data.Debts.Select(d => new DebtDto(d.FarmerId, d.FarmerName, d.Amount, d.Principal, d.Extra)));
            // Ví gom: tuổi tính theo đồng hồ thật (thời gian game đóng cũng tính), khoản quá cửa sổ gom thì engine bỏ.
            var nowUtc = DateTime.UtcNow;
            var pool = data.Pool.Select(p => new PoolEntryDto(p.FarmerId, p.Kind, p.ItemId, p.Skill, p.Amount, p.Points,
                (long)Math.Max(0, (nowUtc - p.RecordedAtUtc).TotalSeconds * 60))).ToList();
            engine.ImportPool(pool, nowTick);
            engine.ImportPenalties(data.Penalties.Select(p => new PenaltyDto(p.FarmerId, p.UntilDay)));
            if (DateTime.UtcNow - data.SavedAtUtc > maxAge) return data.Debts.Count + pool.Count;
            var now = DateTime.UtcNow;
            var list = data.Items.Select(i => new PendingRevertDto(
                i.FarmerId, i.FarmerName, i.RuleId, i.Kind, i.ItemId, i.Amount, i.Skill, i.ToLevel,
                (long)Math.Max(0, (i.DueAtUtc - now).TotalSeconds * 60))).ToList();
            engine.ImportPending(list, nowTick);
            return list.Count + data.Debts.Count + pool.Count;
        }
        catch (Exception ex)
        {
            _monitor.Log($"Không đọc được hàng chờ hủy ngầm: {ex.Message}", LogLevel.Trace);
            return 0;
        }
    }
}
