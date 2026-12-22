using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>Một dòng của bảng điểm.</summary>
internal sealed record ScoreRow(long Id, string Name, bool IsHost, bool Trusted, ScoreLevel Level, double Score, bool SuspectMods, bool NoSmapi);

/// <summary>Dữ liệu và hành động bảng điểm cần từ ModEntry (menu chỉ lo phần vẽ và nhập liệu).</summary>
internal sealed class ScoreboardActions
{
    public Func<List<ScoreRow>> Rows { get; init; } = null!;
    /// <summary>Lý do gần đây và thông tin mod của một người, mỗi phần tử một dòng.</summary>
    public Func<long, List<string>> Details { get; init; } = null!;
    public Action<long> Kick { get; init; } = null!;
    public Action<long> ResetScore { get; init; } = null!;
    public Action OpenSettings { get; init; } = null!;
    public bool IsHost { get; init; }
    /// <summary>Phím đóng bảng điểm (cùng phím đã mở nó).</summary>
    public Keys CloseKey { get; init; } = Keys.F8;
}

/// <summary>Bảng điểm trên màn hình: điểm từng người, lý do gần đây, mod đáng chú ý, kick và xóa điểm ngay trong game.</summary>
internal sealed class ScoreboardMenu : GuardMenuBase
{
    private const int RowHeight = 44;
    private const int ButtonHeight = 56;
    private const int Gap = 14;
    private const int DetailLines = 6;

    private enum HitKind { Row, Kick, Reset, Settings, Close }
    private readonly record struct Hit(Rectangle Bounds, HitKind Kind, long Id);

    private readonly ScoreboardActions _a;
    private readonly List<Hit> _hits = new();
    private Rectangle _inner;
    private int _titleH, _lineH, _visibleRows;
    private int _firstRow;
    private long _selected = -1;
    private long _armedKick = -1;
    private int _armedUntilTick;
    private int _hoverX, _hoverY;

    public ScoreboardMenu(ScoreboardActions actions)
    {
        _a = actions;
        Relayout();
        Game1.playSound("bigSelect");
    }

    private void Relayout()
    {
        int insetX = IClickableMenu.borderWidth + IClickableMenu.spaceToClearSideBorder + 12;
        int insetY = IClickableMenu.borderWidth + 16;
        _titleH = TextHeight(Game1.dialogueFont);
        _lineH = TextHeight(Game1.smallFont) + 2;

        int header = _titleH + Gap + _lineH /*tiêu đề cột*/ + 6;
        int details = Gap + DetailLines * _lineH;
        int footer = Gap + ButtonHeight;
        int chrome = insetY * 2 + header + details + footer;

        width = Math.Min(Game1.uiViewport.Width - 64, 1040);
        int rowCount = Math.Max(1, _a.Rows().Count);
        int fit = Math.Max(3, (Game1.uiViewport.Height - 32 - chrome) / RowHeight);
        _visibleRows = Math.Clamp(rowCount, 3, Math.Min(fit, 8));
        height = chrome + _visibleRows * RowHeight;
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;
        _inner = new Rectangle(xPositionOnScreen + insetX, yPositionOnScreen + insetY, width - insetX * 2, height - insetY * 2);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => Relayout();

    // ---------------- Nhập liệu ----------------

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        foreach (var h in _hits)
        {
            if (!h.Bounds.Contains(x, y)) continue;
            Game1.playSound("smallSelect");
            switch (h.Kind)
            {
                case HitKind.Row: _selected = h.Id; _armedKick = -1; break;
                case HitKind.Kick:
                    if (_armedKick == h.Id && Game1.ticks <= _armedUntilTick) { _a.Kick(h.Id); _armedKick = -1; }
                    else { _armedKick = h.Id; _armedUntilTick = Game1.ticks + 300; } // bấm lần nữa trong 5 giây để xác nhận
                    break;
                case HitKind.Reset: _a.ResetScore(h.Id); break;
                case HitKind.Settings: _a.OpenSettings(); break;
                case HitKind.Close: exitThisMenu(); break;
            }
            return;
        }
    }

    public override void receiveScrollWheelAction(int direction) =>
        _firstRow = Math.Clamp(_firstRow + (direction > 0 ? -1 : 1), 0, Math.Max(0, _a.Rows().Count - _visibleRows));

    public override void receiveKeyPress(Keys key)
    {
        if (Game1.options.doesInputListContain(Game1.options.menuButton, key) || key == _a.CloseKey) exitThisMenu();
    }

    public override void performHoverAction(int x, int y) { _hoverX = x; _hoverY = y; }

    // ---------------- Vẽ ----------------

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.6f);
        Game1.drawDialogueBox(xPositionOnScreen, yPositionOnScreen, width, height, speaker: false, drawOnlyBox: true);
        _hits.Clear();
        var mouse = new Point(_hoverX, _hoverY);
        var rows = _a.Rows();
        _firstRow = Math.Clamp(_firstRow, 0, Math.Max(0, rows.Count - _visibleRows));
        if (_selected < 0 || rows.All(r => r.Id != _selected)) _selected = rows.FirstOrDefault()?.Id ?? -1;
        if (_armedKick >= 0 && (Game1.ticks > _armedUntilTick || _armedKick != _selected)) _armedKick = -1;

        int left = _inner.Left, right = _inner.Right;
        Utility.drawTextWithShadow(b, Fit(Loc.T("Stardew Valley Guard: bảng điểm", "Stardew Valley Guard: scoreboard"), _inner.Width, Game1.dialogueFont), Game1.dialogueFont,
            new Vector2(left, _inner.Top), Game1.textColor);

        // Tiêu đề cột
        int headY = _inner.Top + _titleH + Gap;
        int colName = left + 12, colLevel = left + (int)(_inner.Width * 0.34f), colScore = left + (int)(_inner.Width * 0.50f), colNote = left + (int)(_inner.Width * 0.62f);
        var headColor = new Color(120, 60, 0);
        Utility.drawTextWithShadow(b, Loc.T("Tên", "Name"), Game1.smallFont, new Vector2(colName, headY), headColor);
        Utility.drawTextWithShadow(b, Show(Loc.T("Mức", "Level")), Game1.smallFont, new Vector2(colLevel, headY), headColor);
        Utility.drawTextWithShadow(b, Show(Loc.T("Điểm", "Score")), Game1.smallFont, new Vector2(colScore, headY), headColor);
        Utility.drawTextWithShadow(b, Show(Loc.T("Ghi chú", "Notes")), Game1.smallFont, new Vector2(colNote, headY), headColor);
        int listTop = headY + _lineH + 6;

        if (rows.Count == 0)
            Utility.drawTextWithShadow(b, Fit(Loc.T("Chưa có người chơi nào đang online.", "Nobody is online yet."), _inner.Width, Game1.smallFont), Game1.smallFont, new Vector2(colName, listTop + 8), Game1.textColor);

        for (int i = 0; i < _visibleRows && _firstRow + i < rows.Count; i++)
        {
            var r = rows[_firstRow + i];
            var area = new Rectangle(left, listTop + i * RowHeight, _inner.Width, RowHeight - 4);
            bool sel = r.Id == _selected;
            if (sel) b.Draw(Game1.staminaRect, area, new Color(255, 220, 140) * 0.55f);
            else if (area.Contains(mouse)) b.Draw(Game1.staminaRect, area, Color.White * 0.25f);
            _hits.Add(new Hit(area, HitKind.Row, r.Id));

            Color levelColor = r.Level switch
            {
                ScoreLevel.VeryHigh => Color.DarkRed, ScoreLevel.High => Color.Red, ScoreLevel.Medium => new Color(200, 100, 0),
                ScoreLevel.Low => new Color(150, 120, 0), _ => Game1.textColor,
            };
            DrawTextVCentered(b, Fit(r.Name + (r.IsHost ? " (host)" : ""), colLevel - colName - 12, Game1.smallFont), Game1.smallFont, colName, area, Game1.textColor);
            DrawTextVCentered(b, Show(Messages.LevelName(r.Level)), Game1.smallFont, colLevel, area, levelColor);
            DrawTextVCentered(b, r.Score.ToString("0.#"), Game1.smallFont, colScore, area, Game1.textColor);
            var notes = new List<string>();
            if (r.IsHost) notes.Add(Loc.T("không theo dõi", "not watched"));
            if (r.Trusted) notes.Add(Loc.T("tin tưởng", "trusted"));
            if (r.SuspectMods) notes.Add(Loc.T("có mod đáng chú ý", "has a notable mod"));
            if (r.NoSmapi) notes.Add(Loc.T("không có SMAPI", "no SMAPI"));
            DrawTextVCentered(b, Fit(string.Join(", ", notes), right - colNote - 8, Game1.smallFont), Game1.smallFont, colNote, area, Game1.textColor);
        }

        // Khung chi tiết người đang chọn
        int detailTop = listTop + _visibleRows * RowHeight + Gap;
        var detailBox = new Rectangle(left, detailTop, _inner.Width, DetailLines * _lineH + 8);
        b.Draw(Game1.staminaRect, detailBox, Color.Black * 0.12f);
        var lines = _selected >= 0 ? _a.Details(_selected) : new List<string>();
        // Nếu còn dòng bị cắt thì dành riêng dòng cuối cho "... và N dòng nữa", không vẽ chồng lên dòng nội dung.
        bool more = lines.Count > DetailLines;
        int shown = more ? DetailLines - 1 : lines.Count;
        for (int i = 0; i < shown; i++)
            Utility.drawTextWithShadow(b, Fit(lines[i], detailBox.Width - 16, Game1.smallFont), Game1.smallFont,
                new Vector2(detailBox.X + 8, detailBox.Y + 4 + i * _lineH), Game1.textColor);
        if (more)
            Utility.drawTextWithShadow(b, Fit(Loc.T($"... và {lines.Count - shown} dòng nữa (xem log hoặc lệnh svguard explain)", $"... and {lines.Count - shown} more (see the log or svguard explain)"), detailBox.Width - 16, Game1.smallFont), Game1.smallFont,
                new Vector2(detailBox.X + 8, detailBox.Y + 4 + shown * _lineH), headColor);

        // Nút dưới cùng: bốn nút chia đều
        int btnW = Math.Clamp((_inner.Width - 3 * Gap) / 4, 110, 240);
        int btnY = _inner.Bottom - ButtonHeight;
        var sel0 = rows.FirstOrDefault(r => r.Id == _selected);
        bool canKick = _a.IsHost && sel0 != null && !sel0.IsHost;
        bool armed = canKick && _armedKick == _selected;
        var kick = new Rectangle(left, btnY, btnW, ButtonHeight);
        var reset = new Rectangle(kick.Right + Gap, btnY, btnW, ButtonHeight);
        var settings = new Rectangle(reset.Right + Gap, btnY, btnW, ButtonHeight);
        var close = new Rectangle(right - btnW, btnY, btnW, ButtonHeight);
        DrawButton(b, kick, armed ? Loc.T($"Bấm lại: kick {sel0!.Name}", $"Click again: kick {sel0!.Name}") : "Kick", canKick ? mouse : new Point(-1, -1), canKick ? (armed ? Color.OrangeRed : new Color(255, 180, 160)) : Color.Gray);
        DrawButton(b, reset, Loc.T("Xóa điểm", "Clear score"), sel0 != null ? mouse : new Point(-1, -1), sel0 != null ? Color.White : Color.Gray);
        DrawButton(b, settings, Loc.T("Cài đặt", "Settings"), mouse, Color.White);
        DrawButton(b, close, Loc.T("Đóng", "Close"), mouse, Color.White);
        if (canKick) _hits.Add(new Hit(kick, HitKind.Kick, _selected));
        if (sel0 != null) _hits.Add(new Hit(reset, HitKind.Reset, _selected));
        _hits.Add(new Hit(settings, HitKind.Settings, -1));
        _hits.Add(new Hit(close, HitKind.Close, -1));
        drawMouse(b);
    }
}
