using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Hoàn tác một dòng nhật ký khi host thấy mod phạt nhầm: trả tiền, xóa nợ, trừ lại điểm, khôi phục cây, gỡ hình phạt lên đồ. Mỗi dòng chỉ hoàn tác một lần,
/// kết quả ghi thành một dòng nhật ký mới. Chỉ host. Việc nào không làm được (người chơi không online, cây đã bị dọn hay đã qua ngày) thì trả về lý do và
/// không đánh dấu đã hoàn tác để thử lại sau.
/// </summary>
internal sealed partial class ModEntry
{
    public (bool ok, string message) UndoEvent(long seq)
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer) return (false, "Chỉ host đang trong ván mới hoàn tác được.");
        var e = _feed.FindBySeq(seq);
        if (e == null) return (false, "Không thấy dòng này trong nhật ký.");
        if (e.Undone) return (false, "Dòng này đã hoàn tác rồi.");
        if (e.UndoKind.Length == 0) return (false, "Dòng này không hoàn tác được.");
        var d = UndoPayload.Decode(e.UndoData);
        long id = UndoPayload.Long(d, "farmer", e.FarmerId);
        string name = Game1.getFarmer(id)?.Name ?? (e.FarmerName.Length > 0 ? e.FarmerName : id.ToString());
        (bool ok, string msg) r;
        try
        {
            r = e.UndoKind switch
            {
                UndoKinds.Money or UndoKinds.Refund => RefundMoney(id, name, UndoPayload.Int(d, "amount")),
                UndoKinds.Debt => UndoDebt(id, name, UndoPayload.Int(d, "amount")),
                UndoKinds.Score => UndoScore(id, name, UndoPayload.Num(d, "points")),
                UndoKinds.Crop => UndoCrops(d, name),
                UndoKinds.PenaltyMachine => UndoMachine(id, name, d),
                UndoKinds.PenaltyAnimal => UndoAnimals(id, name, UndoPayload.Int(d, "points")),
                UndoKinds.PenaltyCrop => UndoPenaltyCrops(id, name, d),
                UndoKinds.ChestItem => UndoChestItem(name, d),
                UndoKinds.FixMachine or UndoKinds.FixAnimal => UndoWorldFix(e.UndoKind, d),
                _ => (false, "Loại hoàn tác này chưa hỗ trợ."),
            };
        }
        catch (Exception ex)
        {
            Monitor.Log($"Lỗi khi hoàn tác dòng {seq}: {ex.Message}", LogLevel.Warn);
            return (false, "Hoàn tác lỗi (xem console SMAPI).");
        }
        if (!r.ok) return r;
        if (e.UndoKind is UndoKinds.PenaltyMachine or UndoKinds.PenaltyAnimal or UndoKinds.PenaltyCrop) _engine.ClearPenalty(id);   // gỡ luôn hạn phạt lên đồ
        _feed.MarkUndone(seq);
        string what = e.Text.Length > 90 ? e.Text.Substring(0, 90) + "..." : e.Text;
        WriteLog($"UNDO seq={seq} kind={e.UndoKind} farmer={id} name={name} :: {r.msg} (dòng gốc: {e.Text})");
        Note(EventSeverity.Info, EventCategory.Action, id, name, $"Đã hoàn tác \"{what}\": {r.msg}");
        SaveFeed(force: true);
        return r;
    }

    private (bool ok, string msg) RefundMoney(long id, string name, int amount)
    {
        if (amount <= 0) return (false, "Không có khoản tiền nào để trả lại.");
        var farmer = Game1.getOnlineFarmers().FirstOrDefault(f => f.UniqueMultiplayerID == id);
        if (farmer == null) return (false, $"{name} không online: thử lại khi họ vào ván.");
        if (!Game1.player.team.useSeparateWallets.Value) return (false, "Ván đang dùng ví chung: mod không trả tiền theo từng người.");
        Game1.player.team.AddIndividualMoney(farmer, amount);
        _engine.NotifyRefund(id, amount, Game1.ticks);
        return (true, $"đã trả lại {amount:N0}g cho {name}");
    }

    private (bool ok, string msg) UndoDebt(long id, string name, int amount)
    {
        if (amount <= 0) return (false, "Không có khoản nợ nào để xóa.");
        int forgiven = _engine.ForgiveDebtAmount(id, amount);
        int paid = amount - forgiven;                                 // phần người đó đã bị trừ rồi
        if (paid <= 0) return (true, $"đã xóa {forgiven:N0}g nợ của {name}");
        var (ok, msg) = RefundMoney(id, name, paid);
        if (!ok) return (forgiven > 0, forgiven > 0 ? $"đã xóa {forgiven:N0}g nợ nhưng chưa trả được {paid:N0}g đã trừ ({msg})" : msg);
        return (true, forgiven > 0 ? $"đã xóa {forgiven:N0}g nợ và trả lại {paid:N0}g đã trừ của {name}" : $"nợ đã trả hết nên trả lại {paid:N0}g cho {name}");
    }

    private (bool ok, string msg) UndoScore(long id, string name, double points)
    {
        if (points <= 0) return (false, "Không có điểm nào để trừ.");
        _engine.AdjustScore(id, -points, Game1.ticks, (int)Game1.stats.DaysPlayed);
        return (true, $"đã trừ {points:0.#} điểm nghi ngờ của {name}");
    }

    private static HoeDirt? DirtAt(GameLocation loc, Vector2 tile)
    {
        if (loc.terrainFeatures.TryGetValue(tile, out var tf) && tf is HoeDirt hd) return hd;
        if (loc.Objects.TryGetValue(tile, out var obj) && obj is StardewValley.Objects.IndoorPot pot) return pot.hoeDirt.Value;
        return null;
    }

    private (bool ok, string msg) UndoCrops(Dictionary<string, string> d, string name)
    {
        var loc = Game1.getLocationFromName(d.GetValueOrDefault("loc") ?? "");
        var items = (d.GetValueOrDefault("items") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (loc == null || items.Length == 0) return (false, "Không tìm thấy địa điểm của cây.");
        int restored = 0;
        foreach (var it in items)
        {
            var p = it.Split('~');
            if (p.Length < 6 || !int.TryParse(p[0], out int x) || !int.TryParse(p[1], out int y) || !int.TryParse(p[3], out int phase) || !int.TryParse(p[4], out int day)) continue;
            bool full = p[5] == "1";
            var tile = new Vector2(x, y);
            var crop = DirtAt(loc, tile)?.crop;
            if (crop == null || crop.indexOfHarvest.Value != p[2]) continue;         // đã bị dọn, thu hoạch hay đổi loại
            crop.dead.Value = false;                                                  // cây bị làm héo thì cho sống lại
            crop.currentPhase.Value = phase;
            crop.dayOfCurrentPhase.Value = day;
            crop.fullyGrown.Value = full;
            crop.updateDrawMath(tile);
            _engine.RebaseCrop(loc.NameOrUniqueName, x, y, p[2], phase, day, full);   // không tính là cây lớn bất thường lần nữa
            restored++;
        }
        if (restored == 0) return (false, "Không khôi phục được cây nào: cây đã bị dọn, thu hoạch hay đã qua ngày.");
        int gone = items.Length - restored;
        return (true, $"đã khôi phục {restored}/{items.Length} cây của {name}" + (gone > 0 ? $"; {gone} cây không còn khôi phục được (đã bị dọn hay thu hoạch)" : ""));
    }

    private (bool ok, string msg) UndoMachine(long id, string name, Dictionary<string, string> d)
    {
        var loc = Game1.getLocationFromName(d.GetValueOrDefault("loc") ?? "");
        int x = UndoPayload.Int(d, "x"), y = UndoPayload.Int(d, "y"), extra = UndoPayload.Int(d, "extra");
        if (loc == null || !loc.Objects.TryGetValue(new Vector2(x, y), out var obj) || obj.owner.Value != id)
            return (false, "Không thấy máy đó nữa (đã dỡ hoặc đổi).");
        if (obj.MinutesUntilReady > extra) { obj.MinutesUntilReady -= extra; return (true, $"đã bớt {extra} phút chạy chậm của máy {obj.DisplayName} của {name}; hình phạt máy chậm đã gỡ"); }
        return (true, $"máy {obj.DisplayName} đã chạy xong nên không còn gì để bớt; hình phạt máy chậm đã gỡ");
    }

    private (bool ok, string msg) UndoAnimals(long id, string name, int points)
    {
        int n = 0;
        foreach (var loc in AllLocationsForUndo())
            foreach (var a in loc.animals.Values)
            {
                if (a.ownerID.Value != id) continue;
                a.happiness.Value = Math.Min(255, a.happiness.Value + points);
                a.friendshipTowardFarmer.Value = Math.Min(1000, a.friendshipTowardFarmer.Value + points);
                n++;
            }
        return (true, n > 0 ? $"đã cộng lại {points} tâm trạng và tình cảm cho {n} vật nuôi của {name}; hình phạt vật nuôi đã gỡ" : $"không còn vật nuôi nào của {name}; hình phạt vật nuôi đã gỡ");
    }

    private (bool ok, string msg) UndoPenaltyCrops(long id, string name, Dictionary<string, string> d)
    {
        var items = (d.GetValueOrDefault("items") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        int restored = 0;
        foreach (var it in items)
        {
            var p = it.Split('~');
            if (p.Length < 8 || !int.TryParse(p[1], out int x) || !int.TryParse(p[2], out int y) || !int.TryParse(p[4], out int phaseAfter) || !int.TryParse(p[5], out int dayAfter)
                || !int.TryParse(p[6], out int phaseNow) || !int.TryParse(p[7], out int dayNow)) continue;
            var loc = Game1.getLocationFromName(p[0]);
            var tile = new Vector2(x, y);
            var crop = loc == null ? null : DirtAt(loc, tile)?.crop;
            if (crop == null || crop.indexOfHarvest.Value != p[3] || crop.dead.Value) continue;
            if (crop.currentPhase.Value != phaseNow || crop.dayOfCurrentPhase.Value != dayNow) continue;   // đã lớn tiếp sau đêm đó: không đụng
            crop.currentPhase.Value = phaseAfter;
            crop.dayOfCurrentPhase.Value = dayAfter;
            crop.updateDrawMath(tile);
            _engine.RebaseCrop(loc!.NameOrUniqueName, x, y, p[3], phaseAfter, dayAfter, crop.fullyGrown.Value);
            restored++;
        }
        return (true, restored > 0 ? $"đã cho {restored} cây của {name} lớn lại phần đêm bị bỏ; hình phạt cây đã gỡ" : $"cây đã lớn tiếp hoặc không còn nên không bù thêm; hình phạt cây đã gỡ");
    }

    private static IEnumerable<GameLocation> AllLocationsForUndo()
    {
        var list = new List<GameLocation>();
        Utility.ForEachLocation(l => { list.Add(l); return true; }, includeInteriors: true);
        return list;
    }

    private void CmdUndo(string arg)
    {
        if (!RequireHost()) return;
        string a = arg.Trim();
        if (long.TryParse(a, out long seq))
        {
            var (ok, msg) = UndoEvent(seq);
            Monitor.Log((ok ? "Đã hoàn tác: " : "Không hoàn tác được: ") + msg, ok ? LogLevel.Info : LogLevel.Warn);
            return;
        }
        var list = _feed.Undoable().Take(15).ToList();
        if (list.Count == 0) { Monitor.Log("Không có dòng nào hoàn tác được trong nhật ký.", LogLevel.Info); return; }
        Monitor.Log("Các dòng hoàn tác được (mới nhất trước). Dùng: svguard undo <số>", LogLevel.Info);
        foreach (var e in list) Monitor.Log($"  [{e.Seq}] {e.RealTime:HH:mm:ss} {e.Text}", LogLevel.Info);
    }
}
