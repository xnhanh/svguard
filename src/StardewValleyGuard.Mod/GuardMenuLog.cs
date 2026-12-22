using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Tab "Nhật ký" của menu: danh sách các sự kiện mod đã thấy, mỗi dòng có giờ và một câu tiếng Việt dễ hiểu (ai làm gì, mod đã phản ứng ra sao).
/// Lọc theo nhóm (Bị bắt, Phản ứng, Hệ thống), theo người chơi và theo mức (chỉ cảnh báo trở lên). Rê chuột hoặc bấm vào một dòng để xem đầy đủ
/// ở ô gợi ý bên dưới. Nhật ký chỉ lưu trong bộ nhớ từ lúc mở game; log đầy đủ nằm trong thư mục logs của mod.
/// </summary>
internal sealed partial class GuardMenu
{
    private const string LogTabName = "Nhật ký";
    private const int TimeColumnWidth = 132;   // đủ cho "00/00 00:00" (≈97px) cộng đệm

    private readonly EventFeed _feed;
    private int _logCat = -1;                  // -1 là mọi nhóm
    private long _logPlayer;                   // 0 là mọi người
    private bool _logOnlyWarn;
    private List<GuardEvent> _logEvents = new();
    private long _logSelected = -1;            // Seq của dòng đang chọn
    private GuardEvent? _logHover;
    private readonly Func<long, (bool ok, string message)>? _onUndo;
    private long _undoArmSeq = -1;
    private long _undoArmUntil;
    private string _undoMsg = "";
    private bool _undoMsgOk;
    private long _undoMsgUntil;

    private bool IsLogTab => _tab == _tabs.Length - 1;
    private int TotalRows => IsLogTab ? _logEvents.Count : _rows.Count;
    private int PageRows => IsLogTab ? Math.Max(1, _visibleRows - 1) : _visibleRows;   // dòng đầu của vùng danh sách là hàng nút lọc


    private GuardEvent? SelectedEvent => _logEvents.FirstOrDefault(x => x.Seq == _logSelected);

    private void ClickUndo()
    {
        var e = SelectedEvent;
        long now = Game1.ticks;
        if (e == null) { SetUndoMsg(Loc.T("Bấm vào một dòng trong nhật ký trước, rồi bấm Hoàn tác.", "Click a row in the log first, then press Undo."), false); return; }
        if (e.Undone) { SetUndoMsg(Loc.T("Dòng này đã hoàn tác rồi.", "This row was already undone."), false); return; }
        if (e.UndoKind.Length == 0) { SetUndoMsg(Loc.T("Dòng này không hoàn tác được (chỉ các dòng phản ứng, phạt và điểm).", "This row can not be undone (only reaction, penalty and score rows can)."), false); return; }
        if (_onUndo == null) { SetUndoMsg(Loc.T("Hoàn tác chỉ dùng được trên máy host.", "Undo only works on the host machine."), false); return; }
        if (_undoArmSeq != e.Seq || now > _undoArmUntil)
        {
            _undoArmSeq = e.Seq; _undoArmUntil = now + 360;                      // bấm hai lần trong khoảng 6 giây mới hoàn tác, tránh bấm nhầm
            SetUndoMsg(Loc.T("Bấm Hoàn tác một lần nữa để xác nhận.", "Press Undo once more to confirm."), true);
            return;
        }
        _undoArmSeq = -1;
        var (ok, msg) = _onUndo(e.Seq);
        SetUndoMsg((ok ? Loc.T("Đã hoàn tác: ", "Undone: ") : Loc.T("Không hoàn tác được: ", "Could not undo: ")) + msg, ok);
        RefreshLog();
    }

    private void SetUndoMsg(string msg, bool ok) { _undoMsg = msg; _undoMsgOk = ok; _undoMsgUntil = Game1.ticks + 480; }

    private void DrawUndoButton(SpriteBatch b, Rectangle r, Point mouse)
    {
        var e = SelectedEvent;
        bool armed = e != null && _undoArmSeq == e.Seq && Game1.ticks <= _undoArmUntil;
        bool can = e != null && e.CanUndo;
        string label = armed ? Loc.T("Chắc chắn?", "Sure?") : Loc.T("Hoàn tác", "Undo");
        DrawButton(b, r, label, mouse, armed ? new Color(240, 150, 120) : can ? new Color(190, 170, 230) : new Color(200, 200, 200));
    }
    private void RefreshLog()
    {
        _logEvents = _feed.Query(_logCat < 0 ? null : EventCategory.All[_logCat], _logPlayer, _logOnlyWarn ? EventSeverity.Warning : EventSeverity.Info);
        ClampScroll();
    }

    private void HandleLogHit(Hit h)
    {
        switch (h.Kind)
        {
            case HitKind.LogChip: _logCat = h.Index; First = 0; break;
            case HitKind.LogSeverity: _logOnlyWarn = !_logOnlyWarn; First = 0; break;
            case HitKind.LogUndo: ClickUndo(); break;
            case HitKind.LogPlayer:
            {
                var players = _feed.Players();
                int cur = players.FindIndex(p => p.id == _logPlayer);                 // -1: đang là tất cả
                int next = cur + 1;
                _logPlayer = next >= players.Count ? 0 : players[next].id;
                First = 0;
                break;
            }
            case HitKind.LogRow:
                if (h.Index >= 0 && h.Index < _logEvents.Count) _logSelected = _logEvents[h.Index].Seq;
                break;
        }
        RefreshLog();
    }

    /// <summary>Màu thanh bên trái mỗi dòng theo mức (chữ vẫn nâu đậm để dễ đọc).</summary>
    private static Color SeverityColor(EventSeverity s) => s switch
    {
        EventSeverity.Info => new Color(120, 120, 120),
        EventSeverity.Notice => new Color(190, 160, 40),
        EventSeverity.Warning => new Color(210, 120, 20),
        EventSeverity.Danger => new Color(190, 30, 30),
        _ => new Color(90, 50, 150),            // Action: mod đã hủy, phạt, làm héo
    };

    private static string SeverityName(EventSeverity s) => s switch
    {
        EventSeverity.Info => Loc.T("thông tin", "info"), EventSeverity.Notice => Loc.T("lưu ý", "notice"), EventSeverity.Warning => Loc.T("có vẻ cheat", "looks like cheating"),
        EventSeverity.Danger => Loc.T("cheat rõ", "clear cheating"), _ => Loc.T("mod đã phản ứng", "mod reacted"),
    };

    private string EntryText(GuardEvent e) => e.Text + (e.Count > 1 ? $" (x{e.Count})" : "") + (e.Undone ? Loc.T(" [đã hoàn tác]", " [undone]") : "");

    private void DrawLogList(SpriteBatch b, Point mouse, int listTop, int left, int rowsRight)
    {
        RefreshLog();
        _logHover = null;

        // Hàng nút lọc
        int total = rowsRight - left, gap = 6;
        int playerW = total * 26 / 100, sevW = total * 19 / 100;
        int chipW = Math.Max(40, (total - playerW - sevW - 5 * gap) / 4);
        int chipH = RowHeight - 10, y = listTop + 3, x = left;
        string[] chipLabels = { Loc.T("Tất cả", "All"), Loc.Tr(EventCategory.Caught), Loc.Tr(EventCategory.Action), Loc.Tr(EventCategory.System) };
        for (int i = 0; i < chipLabels.Length; i++)
        {
            var r = new Rectangle(x, y, chipW, chipH);
            bool on = _logCat == i - 1;
            DrawButton(b, r, chipLabels[i], mouse, on ? new Color(255, 225, 150) : new Color(220, 210, 200));
            if (on) b.Draw(Game1.staminaRect, new Rectangle(r.X + 6, r.Bottom - 6, r.Width - 12, 3), Brown);
            _hits.Add(new Hit(r, HitKind.LogChip, i - 1));
            x += chipW + gap;
        }
        string pname = _logPlayer == 0 ? Loc.T("Tất cả", "All") : (_feed.Players().FirstOrDefault(p => p.id == _logPlayer).name ?? "?");
        var pr = new Rectangle(x, y, playerW, chipH);
        DrawButton(b, pr, Loc.T("Người: ", "Player: ") + pname, mouse, _logPlayer == 0 ? new Color(220, 210, 200) : new Color(255, 225, 150));
        _hits.Add(new Hit(pr, HitKind.LogPlayer, -1));
        x += playerW + gap;
        var sr = new Rectangle(x, y, rowsRight - x, chipH);
        DrawButton(b, sr, _logOnlyWarn ? Loc.T("Chỉ cảnh báo", "Warnings only") : Loc.T("Mọi mức", "All levels"), mouse, _logOnlyWarn ? new Color(255, 225, 150) : new Color(220, 210, 200));
        _hits.Add(new Hit(sr, HitKind.LogSeverity, -1));

        // Danh sách sự kiện (mới nhất ở trên)
        int top = listTop + RowHeight;
        if (_logEvents.Count == 0)
        {
            var lines = WrapLines(_feed.Count == 0
                ? Loc.T("Chưa có sự kiện nào. Nhật ký sẽ hiện các lần bắt cheat, hủy và phạt kể từ lúc mở game (log đầy đủ nằm trong thư mục logs của mod).", "No events yet. The log shows cheats caught, reverts and fines since the game was opened (the full log is in the mod's logs folder).")
                : Loc.T("Không có sự kiện nào khớp bộ lọc. Bấm \"Tất cả\" hay \"Mọi mức\" để xem thêm.", "No events match the filter. Press \"All\" or \"All levels\" to see more."), rowsRight - left - 16, Game1.smallFont, 3);
            for (int k = 0; k < lines.Count; k++)
                Utility.drawTextWithShadow(b, lines[k], Game1.smallFont, new Vector2(left + 8, top + 10 + k * _lineH), Ink);
            return;
        }
        int shown = Math.Min(PageRows, _logEvents.Count - First);
        for (int i = 0; i < shown; i++)
        {
            int idx = First + i;
            var e = _logEvents[idx];
            var row = new Rectangle(left, top + i * RowHeight, rowsRight - left, RowHeight);
            bool hover = row.Contains(mouse);
            if (hover) _logHover = e;
            if (e.Seq == _logSelected) b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y + 2, row.Width, row.Height - 4), new Color(255, 225, 150) * 0.35f);
            else if (hover) b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y + 2, row.Width, row.Height - 4), Color.White * 0.25f);
            else if (i % 2 == 1) b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y + 2, row.Width, row.Height - 4), Color.Black * 0.04f);
            b.Draw(Game1.staminaRect, new Rectangle(row.X + 2, row.Y + 5, 6, row.Height - 10), SeverityColor(e.Severity));

            string time = e.RealTime.Date == DateTime.Today ? e.RealTime.ToString("HH:mm:ss") : e.RealTime.ToString("dd/MM HH:mm");
            Utility.drawTextWithShadow(b, time, Game1.smallFont, new Vector2(row.X + 16, row.Y + (RowHeight - TextHeight(Game1.smallFont)) / 2f), Ink);
            var text = WrapLines(EntryText(e), row.Width - TimeColumnWidth - 24, Game1.smallFont, 2);
            float ty = row.Y + (RowHeight - text.Count * _lineH) / 2f;
            for (int k = 0; k < text.Count; k++)
                Utility.drawTextWithShadow(b, text[k], Game1.smallFont, new Vector2(row.X + 16 + TimeColumnWidth, ty + k * _lineH), Game1.textColor);
            _hits.Add(new Hit(row, HitKind.LogRow, idx));
        }
    }

    private void DrawLogHint(SpriteBatch b, Rectangle hintBox, float textW)
    {
        void Line(string t, int line, Color c) =>
            Utility.drawTextWithShadow(b, t, Game1.smallFont, new Vector2(hintBox.X + 8, hintBox.Y + 6 + line * _lineH), c);
        if (_undoMsg.Length > 0 && Game1.ticks <= _undoMsgUntil)
        {
            var ml = WrapLines(_undoMsg, textW, Game1.smallFont, HintLines);
            for (int k = 0; k < ml.Count; k++) Line(ml[k], k, _undoMsgOk ? Ink : Color.DarkRed);
            return;
        }
        var e = _logHover ?? _logEvents.FirstOrDefault(x => x.Seq == _logSelected);
        if (e == null)
        {
            var lines = WrapLines(Loc.T("Rê chuột hoặc bấm vào một dòng để xem đầy đủ; chọn dòng phạt nhầm rồi bấm Hoàn tác (hai lần) để trả lại. Thanh màu bên trái: xám thông tin, vàng lưu ý, cam có vẻ cheat, đỏ cheat rõ, tím mod đã phản ứng (hủy, phạt, làm héo).", "Hover or click a row to read it in full; select a wrongly penalized row and press Undo (twice) to restore it. Color bar on the left: grey info, yellow notice, orange looks like cheating, red clear cheating, purple mod reacted (revert, fine, wither)."), textW, Game1.smallFont, HintLines);
            for (int k = 0; k < lines.Count; k++) Line(lines[k], k, Game1.textColor);
            return;
        }
        var full = WrapLines(EntryText(e), textW, Game1.smallFont, HintLines - 1);
        for (int k = 0; k < full.Count; k++) Line(full[k], k, Game1.textColor);
        string who = e.FarmerName.Length > 0 ? e.FarmerName : "chung";
        Line(Fit($"{e.RealTime:dd/MM HH:mm:ss}   |   {e.GameTimeText}   |   {e.Category}   |   {SeverityName(e.Severity)}   |   {who}" + (e.Undone ? Loc.T("   |   đã hoàn tác", "   |   undone") : e.CanUndo ? Loc.T("   |   hoàn tác được", "   |   can be undone") : ""), textW, Game1.smallFont), HintLines - 1, Ink);
    }
}
