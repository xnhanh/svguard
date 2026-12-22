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
        if (!Context.IsWorldReady || !Context.IsMainPlayer) return (false, Loc.T("Chỉ host đang trong ván mới hoàn tác được.", "Only the host in a running game can undo."));
        var e = _feed.FindBySeq(seq);
        if (e == null) return (false, Loc.T("Không thấy dòng này trong nhật ký.", "This row is not in the log."));
        if (e.Undone) return (false, Loc.T("Dòng này đã hoàn tác rồi.", "This row was already undone."));
        if (e.UndoKind.Length == 0) return (false, Loc.T("Dòng này không hoàn tác được.", "This row can not be undone."));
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
                _ => (false, Loc.T("Loại hoàn tác này chưa hỗ trợ.", "This kind of undo is not supported.")),
            };
        }
        catch (Exception ex)
        {
            Monitor.Log(Loc.T($"Lỗi khi hoàn tác dòng {seq}: {ex.Message}", $"Error while undoing row {seq}: {ex.Message}"), LogLevel.Warn);
            return (false, Loc.T("Hoàn tác lỗi (xem console SMAPI).", "Undo failed (see the SMAPI console)."));
        }
        if (!r.ok) return r;
        if (e.UndoKind is UndoKinds.PenaltyMachine or UndoKinds.PenaltyAnimal or UndoKinds.PenaltyCrop) _engine.ClearPenalty(id);   // gỡ luôn hạn phạt lên đồ
        _feed.MarkUndone(seq);
        string what = e.Text.Length > 90 ? e.Text.Substring(0, 90) + "..." : e.Text;
        WriteLog($"UNDO seq={seq} kind={e.UndoKind} farmer={id} name={name} :: {r.msg} (dòng gốc: {e.Text})");
        Note(EventSeverity.Info, EventCategory.Action, id, name, Loc.T($"Đã hoàn tác \"{what}\": {r.msg}", $"Undone \"{what}\": {r.msg}"));
        SaveFeed(force: true);
        return r;
    }

    private (bool ok, string msg) RefundMoney(long id, string name, int amount)
    {
        if (amount <= 0) return (false, Loc.T("Không có khoản tiền nào để trả lại.", "There is no money to give back."));
        var farmer = Game1.getOnlineFarmers().FirstOrDefault(f => f.UniqueMultiplayerID == id);
        if (farmer == null) return (false, Loc.T($"{name} không online: thử lại khi họ vào ván.", $"{name} is not online: try again when they join."));
        if (!Game1.player.team.useSeparateWallets.Value) return (false, Loc.T("Ván đang dùng ví chung: mod không trả tiền theo từng người.", "This game uses a shared wallet: the mod does not give money back per player."));
        Game1.player.team.AddIndividualMoney(farmer, amount);
        _engine.NotifyRefund(id, amount, Game1.ticks);
        return (true, Loc.T($"đã trả lại {amount:N0}g cho {name}", $"gave back {amount:N0}g to {name}"));
    }

    private (bool ok, string msg) UndoDebt(long id, string name, int amount)
    {
        if (amount <= 0) return (false, Loc.T("Không có khoản nợ nào để xóa.", "There is no debt to clear."));
        int forgiven = _engine.ForgiveDebtAmount(id, amount);
        int paid = amount - forgiven;                                 // phần người đó đã bị trừ rồi
        if (paid <= 0) return (true, Loc.T($"đã xóa {forgiven:N0}g nợ của {name}", $"cleared {forgiven:N0}g of {name}'s debt"));
        var (ok, msg) = RefundMoney(id, name, paid);
        if (!ok) return (forgiven > 0, forgiven > 0 ? Loc.T($"đã xóa {forgiven:N0}g nợ nhưng chưa trả được {paid:N0}g đã trừ ({msg})", $"cleared {forgiven:N0}g of debt but could not give back the {paid:N0}g already taken ({msg})") : msg);
        return (true, forgiven > 0 ? Loc.T($"đã xóa {forgiven:N0}g nợ và trả lại {paid:N0}g đã trừ của {name}", $"cleared {forgiven:N0}g of debt and gave back the {paid:N0}g already taken from {name}") : Loc.T($"nợ đã trả hết nên trả lại {paid:N0}g cho {name}", $"the debt was already paid off, so gave back {paid:N0}g to {name}"));
    }

    private (bool ok, string msg) UndoScore(long id, string name, double points)
    {
        if (points <= 0) return (false, Loc.T("Không có điểm nào để trừ.", "There are no points to remove."));
        _engine.AdjustScore(id, -points, Game1.ticks, (int)Game1.stats.DaysPlayed);
        return (true, Loc.T($"đã trừ {points:0.#} điểm nghi ngờ của {name}", $"removed {points:0.#} suspicion points from {name}"));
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
        if (loc == null || items.Length == 0) return (false, Loc.T("Không tìm thấy địa điểm của cây.", "Could not find the location of the crops."));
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
        if (restored == 0) return (false, Loc.T("Không khôi phục được cây nào: cây đã bị dọn, thu hoạch hay đã qua ngày.", "No crops could be restored: they were cleared, harvested or the day passed."));
        int gone = items.Length - restored;
        return (true, Loc.T($"đã khôi phục {restored}/{items.Length} cây của {name}", $"restored {restored}/{items.Length} crops of {name}") + (gone > 0 ? Loc.T($"; {gone} cây không còn khôi phục được (đã bị dọn hay thu hoạch)", $"; {gone} can no longer be restored (cleared or harvested)") : ""));
    }

    private (bool ok, string msg) UndoMachine(long id, string name, Dictionary<string, string> d)
    {
        var loc = Game1.getLocationFromName(d.GetValueOrDefault("loc") ?? "");
        int x = UndoPayload.Int(d, "x"), y = UndoPayload.Int(d, "y"), extra = UndoPayload.Int(d, "extra");
        if (loc == null || !loc.Objects.TryGetValue(new Vector2(x, y), out var obj) || obj.owner.Value != id)
            return (false, Loc.T("Không thấy máy đó nữa (đã dỡ hoặc đổi).", "That machine is gone (removed or changed)."));
        if (obj.MinutesUntilReady > extra) { obj.MinutesUntilReady -= extra; return (true, Loc.T($"đã bớt {extra} phút chạy chậm của máy {obj.DisplayName} của {name}; hình phạt máy chậm đã gỡ", $"removed {extra} minutes of slowdown from {name}'s {obj.DisplayName}; the slow machine penalty is lifted")); }
        return (true, Loc.T($"máy {obj.DisplayName} đã chạy xong nên không còn gì để bớt; hình phạt máy chậm đã gỡ", $"the {obj.DisplayName} already finished so there is nothing to remove; the slow machine penalty is lifted"));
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
        return (true, n > 0 ? Loc.T($"đã cộng lại {points} tâm trạng và tình cảm cho {n} vật nuôi của {name}; hình phạt vật nuôi đã gỡ", $"gave back {points} mood and friendship to {n} of {name}'s animals; the animal penalty is lifted") : Loc.T($"không còn vật nuôi nào của {name}; hình phạt vật nuôi đã gỡ", $"{name} has no animals left; the animal penalty is lifted"));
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
        return (true, restored > 0 ? Loc.T($"đã cho {restored} cây của {name} lớn lại phần đêm bị bỏ; hình phạt cây đã gỡ", $"let {restored} of {name}'s crops grow the night they skipped; the crop penalty is lifted") : Loc.T($"cây đã lớn tiếp hoặc không còn nên không bù thêm; hình phạt cây đã gỡ", $"the crops already grew or are gone, so nothing is added; the crop penalty is lifted"));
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
            Monitor.Log((ok ? Loc.T("Đã hoàn tác: ", "Undone: ") : Loc.T("Không hoàn tác được: ", "Could not undo: ")) + msg, ok ? LogLevel.Info : LogLevel.Warn);
            return;
        }
        var list = _feed.Undoable().Take(15).ToList();
        if (list.Count == 0) { Monitor.Log(Loc.T("Không có dòng nào hoàn tác được trong nhật ký.", "No rows in the log can be undone."), LogLevel.Info); return; }
        Monitor.Log(Loc.T("Các dòng hoàn tác được (mới nhất trước). Dùng: svguard undo <số>", "Rows that can be undone (newest first). Use: svguard undo <number>"), LogLevel.Info);
        foreach (var e in list) Monitor.Log($"  [{e.Seq}] {e.RealTime:HH:mm:ss} {e.Text}", LogLevel.Info);
    }
}
