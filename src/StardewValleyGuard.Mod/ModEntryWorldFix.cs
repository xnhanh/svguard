using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Sửa thế giới của host khi luật thử nghiệm bắt cheat máy chạy nhanh hay tình cảm vật nuôi, chỉ khi host tự bật ReactFastMachine / ReactAnimalFriendship.
/// Máy và vật nuôi nằm trên bản đồ của host nên sửa có hiệu lực; cheat áp lại mỗi khung hình thì bộ nhận ghi đè của lõi ngừng sửa. Có hoàn tác từ tab Nhật ký.
/// </summary>
internal sealed partial class ModEntry
{
    private void RunWorldFixes(long tick)
    {
        var fixes = _engine.TakeWorldFixes();
        if (fixes.Count == 0) return;
        foreach (var group in fixes.GroupBy(f => (f.Owner, f.Fix.Kind)))
        {
            var done = new List<WorldFix>();
            string who = group.First().OwnerName.Length > 0 ? group.First().OwnerName : (Game1.getFarmer(group.Key.Owner)?.Name ?? group.Key.Owner.ToString());
            foreach (var pf in group)
            {
                try { if (ApplyFix(pf.Fix)) done.Add(pf.Fix); }
                catch (Exception ex) { RecordError("sửa " + pf.Fix.Kind, ex); }
            }
            if (done.Count == 0) continue;
            _engine.ReportWorldFixed(group.Key.Owner, group.Key.Kind, tick);
            bool machine = group.Key.Kind == "machine";
            string items = string.Join(";", done.Take(12).Select(f => machine ? $"{f.Location}~{f.X}~{f.Y}~{f.Was}" : $"{f.Id}~{f.Was}"));
            WriteLog($"WORLD-FIX owner={group.Key.Owner} name={who} kind={group.Key.Kind} count={done.Count}");
            Note(EventSeverity.Action, EventCategory.Action, group.Key.Owner, who,
                machine ? $"Đã đặt lại thời gian chờ của {done.Count} máy của {who} (cheat chạy nhanh máy)" : $"Đã đưa tình cảm của {done.Count} vật nuôi của {who} về mức cũ (cheat tình cảm vật nuôi)", null,
                machine ? UndoKinds.FixMachine : UndoKinds.FixAnimal, UndoPayload.Encode(("farmer", group.Key.Owner), ("items", items)));
        }
    }

    private static bool ApplyFix(WorldFix f)
    {
        if (f.Kind == "machine")
        {
            var loc = Game1.getLocationFromName(f.Location);
            if (loc == null || !loc.Objects.TryGetValue(new Vector2(f.X, f.Y), out var obj) || obj.heldObject.Value == null) return false;
            if (obj.MinutesUntilReady > f.Value && !obj.readyForHarvest.Value) return false;   // đã chậm hơn dự kiến (hay được nạp lại): không đụng
            obj.readyForHarvest.Value = false;
            obj.MinutesUntilReady = f.Value;
            return true;
        }
        var animal = Game1.getFarm().getAllFarmAnimals().FirstOrDefault(a => a.myID.Value == f.Id);
        if (animal == null || animal.friendshipTowardFarmer.Value <= f.Value) return false;
        animal.friendshipTowardFarmer.Value = f.Value;
        return true;
    }

    /// <summary>Hoàn tác khi sửa nhầm: đặt lại đúng số cheat đã thay (máy: số phút; vật nuôi: tình cảm).</summary>
    private (bool ok, string msg) UndoWorldFix(string kind, Dictionary<string, string> d)
    {
        int ok = 0, total = 0;
        foreach (var part in (d.GetValueOrDefault("items") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = part.Split('~');
            total++;
            if (kind == UndoKinds.FixMachine && p.Length == 4)
            {
                var loc = Game1.getLocationFromName(p[0]);
                if (loc == null || !loc.Objects.TryGetValue(new Vector2(int.Parse(p[1]), int.Parse(p[2])), out var obj) || obj.heldObject.Value == null) continue;
                int minutes = int.Parse(p[3]);
                obj.MinutesUntilReady = minutes;
                obj.readyForHarvest.Value = minutes <= 0;
                ok++;
            }
            else if (kind == UndoKinds.FixAnimal && p.Length == 2)
            {
                var animal = Game1.getFarm().getAllFarmAnimals().FirstOrDefault(a => a.myID.Value == long.Parse(p[0]));
                if (animal == null) continue;
                animal.friendshipTowardFarmer.Value = Math.Max(animal.friendshipTowardFarmer.Value, int.Parse(p[1]));
                ok++;
            }
        }
        if (ok == 0) return (false, "Không thấy máy hay vật nuôi đó nữa.");
        return (true, $"đã trả lại {ok}/{total}");
    }
}
