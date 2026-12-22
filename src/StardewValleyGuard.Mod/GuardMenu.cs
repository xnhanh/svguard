using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Menu cài đặt tự vẽ của Stardew Valley Guard, mở bằng phím ` hoặc ~. Không phụ thuộc mod nào khác.
/// Bố cục: bốn tab (Cơ bản, Luật, Hủy ngầm, Nâng cao), mỗi dòng một việc với nút bật/tắt hay +/- rõ ràng, chấm cam khi khác mặc định
/// kèm nút Reset trả về mặc định, thanh gợi ý luôn hiện ở dưới (một câu giải thích, giá trị mặc định và đang đặt), đếm số thay đổi chưa lưu.
/// Sửa trên một bản nháp; bấm Lưu mới áp dụng và ghi config.json, Hủy hoặc Esc thì bỏ.
/// </summary>
internal sealed partial class GuardMenu : GuardMenuBase
{
    private const int RowHeight = 56;
    private const int ScrollColumnWidth = 48;
    private bool _compact;   // kiểu gọn cho màn thấp (xem Layout): bớt đệm giữa các phần
    private int ButtonHeight => _compact ? 46 : 58;
    private int TabHeight => _compact ? 42 : 52;
    private int Gap => _compact ? 6 : 12;
    private const int TabGap = 6;
    private int _hintLines = 4, _usageLines = 2;   // kiểu đầy đủ: 3 dòng giải thích + 1 dòng giá trị, 2 dòng hướng dẫn; kiểu gọn ở màn thấp (xem Layout)
    private int HintLines => _hintLines;

    private enum HitKind { Tab, Toggle, Minus, Plus, Edit, Cycle, ResetRow, ScrollUp, ScrollDown, Save, ResetAll, Cancel, Scoreboard, LogChip, LogPlayer, LogSeverity, LogRow, LogUndo }
    private readonly record struct Hit(Rectangle Bounds, HitKind Kind, int Index);

    private static readonly Color Brown = new(120, 60, 0);
    private static readonly Color Green = new(120, 200, 120);
    private static readonly Color Orange = new(200, 100, 20);          // chỉ dùng cho chấm nhỏ, không dùng cho chữ
    private static readonly Color Ink = new(70, 40, 10);              // chữ phụ màu nâu đậm, đủ tương phản trên nền be

    private readonly ModConfig _live;
    private readonly ModConfig _draft = new();
    private readonly Action<ModConfig> _onSave;
    private readonly Action? _openScoreboard;
    private readonly bool _isHost;

    private readonly List<OptionDef> _all;        // theo bản nháp: đọc và ghi
    private readonly List<OptionDef> _defaults;   // theo cấu hình mặc định
    private readonly List<OptionDef> _liveRows;   // theo cấu hình đang dùng (để đếm thay đổi chưa lưu)
    private readonly string[] _tabs = ConfigSchema.TabOrder.Append(LogTabName).ToArray();
    private int _tab;
    private readonly Dictionary<int, int> _firstRow = new();
    private List<int> _rows = new();              // chỉ số trong _all của tab hiện tại

    private readonly List<Hit> _hits = new();
    private Rectangle _inner;
    private int _titleH, _lineH, _visibleRows;
    private int _hoverX, _hoverY;
    private int _selected = -1;
    private int _confirmIdx = -1;   // dòng thử nghiệm đang chờ bấm lần hai để bật
    private int _editIdx = -1;          // ô số đang gõ tay (-1: không)
    private string _editText = "";

    public GuardMenu(ModConfig live, bool isHost, Action<ModConfig> onSave, Action? openScoreboard = null, bool silent = false, EventFeed? feed = null, bool openLog = false, Func<long, (bool ok, string message)>? onUndo = null)
    {
        _live = live;
        _isHost = isHost;
        _onSave = onSave;
        _openScoreboard = openScoreboard;
        _draft.CopyFrom(live);
        _all = ConfigSchema.Build(() => _draft);
        _defaults = ConfigSchema.Build(() => new ModConfig());
        _liveRows = ConfigSchema.Build(() => _live);
        _feed = feed ?? new EventFeed();
        _onUndo = onUndo;
        SelectTab(openLog ? _tabs.Length - 1 : 0);
        Relayout();
        if (!silent) Game1.playSound("bigSelect");
    }

    // ---------------- Bố cục ----------------

    private void SelectTab(int i)
    {
        CommitEdit();
        _tab = (i + _tabs.Length) % _tabs.Length;
        _rows = Enumerable.Range(0, _all.Count).Where(k => _all[k].Tab == _tabs[_tab]).ToList();
        _selected = -1;
        ClampScroll();
    }

    private int First { get => _firstRow.GetValueOrDefault(_tab); set => _firstRow[_tab] = value; }

    private void ClampScroll() => First = Math.Clamp(First, 0, Math.Max(0, TotalRows - PageRows));

    // Hình học dùng chung cho vẽ, bấm chuột và kiểm tra bố cục (svguard menu check).
    private int _controlW, _controlLeft, _rowsRight, _scrollX, _btnW, _labelW;
    private const int ResetW = 84;

    private void Relayout() => Layout(Game1.uiViewport.Width, Game1.uiViewport.Height);

    private void Layout(int vw, int vh)
    {
        int insetX = IClickableMenu.borderWidth + IClickableMenu.spaceToClearSideBorder + 12;
        // Viền trên của khung dày bằng spaceToClearTopBorder của game (menu gốc đặt nội dung từ đó); tiêu đề nằm dưới mép đó nên không chạm viền cam.
        int insetTop = Math.Max(IClickableMenu.spaceToClearTopBorder, IClickableMenu.borderWidth + 44);
        _titleH = TextHeight(Game1.dialogueFont);
        _lineH = TextHeight(Game1.smallFont) + 2;
        int most = _tabs.Select(t => _all.Count(o => o.Tab == t)).Max();
        int maxHeight = vh - 16;

        // Kiểu đầy đủ: 2 dòng hướng dẫn, ô mô tả 4 dòng. Nếu màn thấp mà chỉ thấy ít hơn 7 dòng thì chuyển kiểu gọn:
        // ẩn dòng hướng dẫn (chỉ giữ khi không phải host, vì đó là cảnh báo), bớt đệm giữa các phần, nút và tab thấp hơn, bớt đệm dưới.
        int insetBottom, header, hintBar, chrome;
        void Measure(bool compact)
        {
            _compact = compact;
            _usageLines = compact ? (_isHost ? 0 : 1) : 2;
            _hintLines = 4;
            insetBottom = compact ? IClickableMenu.borderWidth - 16 : IClickableMenu.borderWidth + 30;
            header = _titleH + 4 + _usageLines * _lineH + Gap + TabHeight + Gap;   // tiêu đề, dòng hướng dẫn, tab
            hintBar = _hintLines * _lineH + 14 + Gap;
            chrome = insetTop + insetBottom + header + hintBar + ButtonHeight;
        }
        insetBottom = header = hintBar = chrome = 0;
        Measure(false);
        if ((maxHeight - chrome) / RowHeight < Math.Min(7, most)) Measure(true);

        // Khung giãn theo cửa sổ: khoảng 90% chiều ngang (chừa 24px mỗi bên ở màn nhỏ), tối thiểu 1040 để màn nhỏ vẫn vừa, tối đa 1700 để màn rất lớn không quá trống.
        width = Math.Min(vw - 48, Math.Clamp(vw * 9 / 10, 1040, 1700));
        int rowsFit = Math.Max(3, (maxHeight - chrome) / RowHeight);
        // Chiều cao khung theo tab nhiều dòng nhất (tối đa vừa màn hình), để chuyển tab không làm khung nhảy.
        _visibleRows = Math.Min(most, rowsFit);
        height = chrome + _visibleRows * RowHeight;

        xPositionOnScreen = (vw - width) / 2;
        yPositionOnScreen = (vh - height) / 2;
        _inner = new Rectangle(xPositionOnScreen + insetX, yPositionOnScreen + insetTop, width - insetX * 2, height - insetTop - insetBottom);

        _scrollX = _inner.Right - ScrollColumnWidth;
        _rowsRight = _scrollX - Gap;
        int rowW = _rowsRight - _inner.Left;
        _controlW = Math.Clamp(rowW * 2 / 5, 190, 270);                 // đủ cho "< Báo và nhắn người chơi >" và "- 10000 điểm KN +"
        _controlLeft = _rowsRight - ResetW - 8 - _controlW;             // cột Reset luôn được giữ chỗ để các nút thẳng hàng
        _labelW = _controlLeft - _inner.Left - 26 - 8;                  // chừa chỗ cho chấm cam bên trái
        _btnW = Math.Clamp((_inner.Width - 3 * Gap) / 4, 150, 240);
        ClampScroll();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => Relayout();

    // ---------------- Trạng thái so sánh ----------------

    private bool DiffersFromDefault(int i) => _all[i].Kind is OptionKind.Bool or OptionKind.Number or OptionKind.Choice
                                              && _all[i].RawValue() != _defaults[i].RawValue();

    private bool DiffersFromLive(int i) => _all[i].Kind is OptionKind.Bool or OptionKind.Number or OptionKind.Choice
                                           && _all[i].RawValue() != _liveRows[i].RawValue();

    private int UnsavedCount() => Enumerable.Range(0, _all.Count).Count(DiffersFromLive);

    private bool TabHasUnsaved(string tab) => Enumerable.Range(0, _all.Count).Any(i => _all[i].Tab == tab && DiffersFromLive(i));

    // ---------------- Nhập liệu ----------------

    public override void receiveLeftClick(int x, int y, bool playSound = true) => Click(x, y, +1);

    public override void receiveRightClick(int x, int y, bool playSound = true) => Click(x, y, -1);

    private void Click(int x, int y, int button)
    {
        bool shift = Game1.oldKBState.IsKeyDown(Keys.LeftShift) || Game1.oldKBState.IsKeyDown(Keys.RightShift);
        if (_editIdx >= 0)
        {
            var onEdit = _hits.FirstOrDefault(k => k.Kind == HitKind.Edit && k.Index == _editIdx && k.Bounds.Contains(x, y));
            if (onEdit.Bounds.Width > 0) return;   // bấm lại đúng ô đang gõ: giữ nguyên
            CommitEdit();                          // bấm chỗ khác: xác nhận số đã gõ
        }
        int pending = _confirmIdx;   // bấm đi chỗ khác thì hủy việc chờ xác nhận bật tính năng thử nghiệm
        _confirmIdx = -1;
        foreach (var h in _hits)
        {
            if (!h.Bounds.Contains(x, y)) continue;
            Game1.playSound("smallSelect");
            switch (h.Kind)
            {
                case HitKind.Tab: SelectTab(h.Index); break;
                case HitKind.Edit: BeginEdit(h.Index); break;
                case HitKind.Toggle:
                {
                    var t = _all[h.Index];
                    _selected = h.Index;
                    // Tính năng thử nghiệm: bấm lần đầu chỉ hiện câu cảnh báo ở ô gợi ý, bấm lần nữa mới bật. Tắt thì không hỏi.
                    if (t.RiskText != null && !t.GetBool!() && pending != h.Index) { _confirmIdx = h.Index; break; }
                    t.SetBool!(!t.GetBool!());
                    break;
                }
                case HitKind.Minus:
                case HitKind.Plus:
                {
                    var n = _all[h.Index];
                    int dir = h.Kind == HitKind.Plus ? +1 : -1;
                    n.SetNum!(ConfigSchema.Nudge(n, n.GetNum!(), dir, big: shift || button < 0));
                    _selected = h.Index;
                    break;
                }
                case HitKind.Cycle: { var c = _all[h.Index]; c.SetChoice!(ConfigSchema.NextChoice(c, c.GetChoice!(), button)); _selected = h.Index; break; }
                case HitKind.ResetRow: _all[h.Index].CopyValueFrom(_defaults[h.Index]); _selected = h.Index; break;
                case HitKind.ScrollUp: First--; ClampScroll(); break;
                case HitKind.ScrollDown: First++; ClampScroll(); break;
                case HitKind.Save: Save(); break;
                case HitKind.ResetAll: if (IsLogTab) { _feed.Clear(); _logSelected = -1; First = 0; } else ResetAll(); break;
                case HitKind.LogChip or HitKind.LogPlayer or HitKind.LogSeverity or HitKind.LogRow or HitKind.LogUndo: HandleLogHit(h); break;
                case HitKind.Cancel: exitThisMenu(); break;
                case HitKind.Scoreboard: exitThisMenu(playSound: false); _openScoreboard?.Invoke(); break;
            }
            return;
        }
    }

    private void ResetAll()
    {
        var d = new ModConfig { MenuKey = _live.MenuKey, ScoreboardKey = _live.ScoreboardKey };
        _draft.CopyFrom(d);
        Game1.playSound("trashcan");
    }

    private void Save()
    {
        _onSave(_draft);
        Game1.playSound("coin");
        exitThisMenu(playSound: false);
    }

    public override void receiveScrollWheelAction(int direction)
    {
        First += direction > 0 ? -2 : 2;
        ClampScroll();
    }

    private static string RevertOnWarning => Loc.T("ĐANG BẬT: chỉ tiền, chỉ ví riêng. Có thể hủy nhầm nếu luật bắt nhầm; tha nợ bằng lệnh svguard revert forgive.", "ON: money only, separate wallets only. It can revert by mistake if a rule gives a false alarm; forgive debt with: svguard revert forgive.");

    private static string TabIntro(string tab) => tab switch
    {
        "Cơ bản" => Loc.T("Những thứ host hay đổi nhất. Rê chuột vào một dòng để xem giải thích.", "What the host changes most often. Hover over a row to read its explanation."),
        "Luật" => Loc.T("Mod đang theo dõi những gì. Tắt luật nào thì mod bỏ qua loại gian lận đó.", "What the mod watches for. Turn a rule off and the mod ignores that kind of cheat."),
        "Phản ứng" => Loc.T("Hủy tiền gian lận là tính năng chính, mặc định TẮT, host tự bật. Có thể hủy nhầm; hoàn tác ở tab Nhật ký. Nợ và phạt tiền còn thử nghiệm.", "Reverting cheated money is the main feature: OFF by default, the host turns it on. It can revert by mistake; undo it in the Log tab. Debt and money fines are still experimental."),
        _ => Loc.T("Ngưỡng và hạn mức ít khi cần đổi. Chấm cam là dòng đã khác mặc định.", "Thresholds and limits that rarely need changing. An orange dot marks a row that differs from the default."),
    };

    /// <summary>Tay cầm: B đóng menu, hai nút vai đổi tab. (Menu thiết kế cho chuột; host chơi bằng tay cầm nên dùng phím hoặc chuột.)</summary>
    public override void receiveGamePadButton(Buttons b)
    {
        if (b == Buttons.B || b == Buttons.Back) exitThisMenu();
        else if (b == Buttons.RightTrigger || b == Buttons.RightShoulder) SelectTab(_tab + 1);
        else if (b == Buttons.LeftTrigger || b == Buttons.LeftShoulder) SelectTab(_tab - 1);
    }

    // ---------------- Kiểm tra bố cục tự động (svguard menu check) ----------------

    /// <summary>
    /// Đo mọi chữ của menu bằng font game ở nhiều kích thước cửa sổ và kiểm tra ký tự font có vẽ được không.
    /// Trả về danh sách vấn đề; rỗng nghĩa là không thấy lỗi. Không vẽ gì ra màn hình.
    /// </summary>
    public List<string> Audit()
    {
        // Đo cả hai ngôn ngữ: chữ tiếng Anh có độ dài khác nên có thể tràn ở chỗ tiếng Việt vừa.
        var all = new List<string>();
        bool saved = Loc.English;
        try
        {
            foreach (bool english in new[] { false, true })
            {
                Loc.English = english;
                foreach (var p in AuditOne()) all.Add(english ? "[EN] " + p : p);
            }
        }
        finally { Loc.English = saved; Relayout(); }
        return all;
    }

    private List<string> AuditOne()
    {
        var problems = new List<string>();
        var small = Game1.smallFont;
        var saved = (width, height, xPositionOnScreen, yPositionOnScreen);
        void Add(string s) { if (!problems.Contains(s)) problems.Add(s); }

        // 1. Ký tự: mọi chữ (sau khi bỏ dấu nếu font thiếu) phải có trong font.
        void Chars(string text, SpriteFont font, string where)
        {
            foreach (char c in Show(text))
                if (c != '\n' && !font.Characters.Contains(c)) Add($"{where}: ký tự '{c}' (U+{(int)c:X4}) font không vẽ được, trong \"{text}\"");
        }
        Chars("Stardew Valley Guard: cài đặt", Game1.dialogueFont, "tiêu đề");
        var strings = new List<(string, string)>();
        foreach (var d in _all)
        {
            strings.Add((d.Text, "nhãn")); strings.Add((d.TipText, "gợi ý")); strings.Add((d.UnitText, "đơn vị"));
            foreach (var c in d.Choices) strings.Add((d.ChoiceLabel(c), "lựa chọn"));
        }
        foreach (var t in _tabs) { strings.Add((t, "tab")); strings.Add((TabIntro(t), "giới thiệu tab")); }
        strings.AddRange(new[] { (RevertOnWarning, "cảnh báo"), ("Đặt lại tất cả", "nút"), ("Bảng điểm", "nút"), ("Hủy", "nút"), ("Lưu", "nút"),
            ("BẬT", "nút"), ("TẮT", "nút"), ("Bấm lần nữa?", "nút"), ("Reset", "nút"), ("Đang đặt: ", "gợi ý"), ("Mặc định: ", "gợi ý"), ("(bấm Reset để về mặc định)", "gợi ý"), ("(đang là mặc định)", "gợi ý") });
        strings.AddRange(new[] { ("Tất cả", "nhật ký"), (EventCategory.Caught, "nhật ký"), (EventCategory.Action, "nhật ký"), (EventCategory.System, "nhật ký"), ("Người: Tất cả", "nhật ký"), ("Chỉ cảnh báo", "nhật ký"), ("Mọi mức", "nhật ký"), ("Xóa nhật ký", "nhật ký"), ("Hoàn tác", "nhật ký"), ("Chắc chắn?", "nhật ký"), ("[đã hoàn tác]", "nhật ký"), ("HH:mm:ss", "nhật ký"), ("Ngày 6, 15:20", "nhật ký") });
        foreach (var (s, w) in strings) if (s.Length > 0) Chars(s, small, w);

        // 2. Kích thước: từ màn hình lớn tới nhỏ nhất game cho phép (cửa sổ 1280x720 với giao diện phóng 150% cho vùng 853x480).
        foreach (var (vw, vh) in new[] { (1920, 1080), (1280, 720), (1024, 600), (853, 480), (800, 600) })
        {
            Layout(vw, vh);
            string at = $"{vw}x{vh}";
            if (xPositionOnScreen < 0 || yPositionOnScreen < 0 || xPositionOnScreen + width > vw || yPositionOnScreen + height > vh)
                Add($"[{at}] khung menu ({width}x{height}) tràn ra ngoài màn hình");
            if (_visibleRows < 5) Add($"[{at}] chỉ hiện {_visibleRows} dòng, quá ít");
            if (_inner.Top - yPositionOnScreen < IClickableMenu.spaceToClearTopBorder) Add($"[{at}] tiêu đề cách mép trên khung chỉ {_inner.Top - yPositionOnScreen}px (cần ≥ {IClickableMenu.spaceToClearTopBorder}px, bằng độ dày viền)");
            if (_labelW < 120) Add($"[{at}] cột nhãn chỉ rộng {_labelW}px");

            bool Truncated(List<string> lines, string original) =>
                lines.Count > 0 && lines[^1].EndsWith("...") && !Show(original).EndsWith("...");
            float W(string s, SpriteFont f = null!) => (f ?? small).MeasureString(Show(s)).X;

            if (W("Stardew Valley Guard: cài đặt", Game1.dialogueFont) > _inner.Width) Add($"[{at}] tiêu đề rộng {W("Stardew Valley Guard: cài đặt", Game1.dialogueFont):0}px > {_inner.Width}px");
            string usage = "Bấm trái vào nút để đổi giá trị, bấm vào con số để gõ số (Enter xác nhận). Bấm phải hoặc giữ Shift: bước lớn. Q/E: đổi tab. Esc: đóng không lưu. Xong thì bấm Lưu.";
            if (Truncated(WrapLines(usage, _inner.Width, small, 2), usage)) Add($"[{at}] dòng hướng dẫn trên cùng bị cắt");

            int tabW = (_inner.Width - TabGap * (_tabs.Length - 1)) / _tabs.Length;
            foreach (var t in _tabs) if (W(t) > tabW - 40) Add($"[{at}] tab \"{t}\" rộng {W(t):0}px > {tabW - 40}px");

            float hintW = _inner.Width - 16;
            foreach (var t in _tabs)
            {
                if (Truncated(WrapLines(TabIntro(t), hintW, small, 2), TabIntro(t))) Add($"[{at}] giới thiệu tab \"{t}\" bị cắt");
            }
            if (Truncated(WrapLines(RevertOnWarning, hintW, small, 2), RevertOnWarning)) Add($"[{at}] cảnh báo hủy ngầm bị cắt");

            for (int i = 0; i < _all.Count; i++)
            {
                var d = _all[i];
                if (d.Kind == OptionKind.Section)
                {
                    if (W(d.Text) > _rowsRight - _inner.Left - 8) Add($"[{at}] tiêu đề nhóm \"{d.Text}\" bị cắt");
                    continue;
                }
                if (Truncated(WrapLines(d.Text, _labelW, small, 2), d.Text)) Add($"[{at}] nhãn \"{d.Text}\" cần quá 2 dòng ở cột {_labelW}px");
                string tip = string.IsNullOrEmpty(d.TipText) ? d.Text : d.TipText;
                string full = d.Text + ": " + tip;
                if (Truncated(WrapLines(full, hintW, small, HintLines - 1), full)) Add($"[{at}] gợi ý của \"{d.Text}\" cần quá {HintLines - 1} dòng");

                float inside = _controlW - 16;
                switch (d.Kind)
                {
                    case OptionKind.Bool:
                        break;
                    case OptionKind.Number:
                    {
                        float room = _controlW - 2 * 52 - 12;
                        foreach (double v in new[] { d.Min, d.Max, d.GetNum!() })
                        {
                            string text = d.FormatNumber(v) + (d.UnitText.Length > 0 ? " " + d.UnitText : "");
                            if (W(text) > room) Add($"[{at}] giá trị \"{text}\" của \"{d.Text}\" rộng {W(text):0}px > chỗ {room:0}px");
                        }
                        break;
                    }
                    case OptionKind.Choice:
                        foreach (var c in d.Choices)
                        {
                            string text = "< " + d.ChoiceLabel(c) + " >";
                            if (W(text) > inside) Add($"[{at}] lựa chọn \"{text}\" của \"{d.Text}\" rộng {W(text):0}px > {inside:0}px");
                        }
                        break;
                }
                string state = $"Đang đặt: {d.ValueText()}   |   Mặc định: {_defaults[i].ValueText()}   (bấm Reset để về mặc định)";
                if (W(state) > hintW) Add($"[{at}] dòng \"Đang đặt\" của \"{d.Text}\" rộng {W(state):0}px > {hintW:0}px");
            }

            {
                int tot = _rowsRight - _inner.Left, pW = tot * 26 / 100, sW = tot * 19 / 100, cW = Math.Max(40, (tot - pW - sW - 30) / 4);
                foreach (var chip in new[] { "Tất cả", EventCategory.Caught, EventCategory.Action, EventCategory.System })
                    if (W(chip) > cW - 16) Add($"[{at}] nút lọc nhật ký \"{chip}\" rộng {W(chip):0}px > {cW - 16}px");
                if (W("Người: Tất cả") > pW - 16) Add($"[{at}] nút người chơi của nhật ký rộng {W("Người: Tất cả"):0}px > {pW - 16}px");
                if (W("Chỉ cảnh báo") > sW - 16) Add($"[{at}] nút mức của nhật ký rộng {W("Chỉ cảnh báo"):0}px > {sW - 16}px");
                if (W("00/00 00:00") > TimeColumnWidth - 22) Add($"[{at}] cột giờ của nhật ký rộng {W("00/00 00:00"):0}px > {TimeColumnWidth - 22}px");
            }
            foreach (var label in new[] { "Đặt lại tất cả", "Xóa nhật ký", "Bảng điểm", "Hoàn tác", "Chắc chắn?", "Hủy", "Lưu (99)" })
                if (W(label) > _btnW - 16) Add($"[{at}] nút \"{label}\" rộng {W(label):0}px > {_btnW - 16}px");
            if (_openScoreboard != null && 4 * _btnW + 3 * Gap > _inner.Width) Add($"[{at}] bốn nút dưới cùng ({4 * _btnW + 3 * Gap}px) rộng hơn khung ({_inner.Width}px)");
            if (_openScoreboard == null && 3 * _btnW + 2 * Gap > _inner.Width) Add($"[{at}] ba nút dưới cùng rộng hơn khung");
        }

        (width, height, xPositionOnScreen, yPositionOnScreen) = saved;
        Relayout();
        return problems;
    }

    // ---------------- Gõ số trực tiếp ----------------

    private void BeginEdit(int idx)
    {
        _editIdx = idx;
        _editText = "";   // gõ là thay hẳn giá trị cũ; Esc hay bấm ra ngoài khi để trống thì giữ nguyên
        _selected = idx;
    }

    private void CommitEdit()
    {
        if (_editIdx < 0) return;
        var d = _all[_editIdx];
        if (MenuHelpers.TryParseTyped(_editText, d.Min, d.Max, d.IsInt, out double v)) d.SetNum!(v);
        _editIdx = -1; _editText = "";
    }

    private void CancelEdit() { _editIdx = -1; _editText = ""; }

    private static char? DigitOf(Keys k) => k >= Keys.D0 && k <= Keys.D9 ? (char)('0' + (k - Keys.D0)) : k >= Keys.NumPad0 && k <= Keys.NumPad9 ? (char)('0' + (k - Keys.NumPad0)) : null;

    /// <summary>Phím khi đang gõ số. Trả true nếu đã xử lý (không để các phím tắt khác như E, Q, Esc chạy).</summary>
    private bool HandleEditKey(Keys key)
    {
        var d = _all[_editIdx];
        if (key == Keys.Enter || key == Keys.Tab) { CommitEdit(); return true; }
        if (key == Keys.Escape) { CancelEdit(); return true; }
        if (key == Keys.Back) { if (_editText.Length > 0) _editText = _editText[..^1]; return true; }
        if (key == Keys.Delete) { _editText = ""; return true; }
        char? c = DigitOf(key) ?? (key is Keys.OemPeriod or Keys.Decimal or Keys.OemComma ? '.' : key is Keys.OemMinus or Keys.Subtract ? '-' : null);
        if (c is char ch) _editText = MenuHelpers.TypeChar(_editText, ch, allowDecimal: !d.IsInt, allowNegative: d.Min < 0);
        return true;   // mọi phím khác bị nuốt trong lúc gõ: không đóng menu hay chuyển tab ngoài ý muốn
    }

    public override void receiveKeyPress(Keys key)
    {
        if (_editIdx >= 0 && HandleEditKey(key)) return;
        if (key == Keys.Escape || key == _live.MenuKey.ToKeys())
        {
            exitThisMenu();
            return;
        }
        if (key is Keys.Right or Keys.E) SelectTab(_tab + 1);
        else if (key is Keys.Left or Keys.Q) SelectTab(_tab - 1);
        else if (key == Keys.Up) { First--; ClampScroll(); }
        else if (key == Keys.Down) { First++; ClampScroll(); }
        else if (key == Keys.PageUp) { First -= PageRows; ClampScroll(); }
        else if (key == Keys.PageDown) { First += PageRows; ClampScroll(); }
    }

    public override void performHoverAction(int x, int y)
    {
        _hoverX = x; _hoverY = y;
    }

    // ---------------- Vẽ ----------------

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.6f);
        Game1.drawDialogueBox(xPositionOnScreen, yPositionOnScreen, width, height, speaker: false, drawOnlyBox: true);
        _hits.Clear();
        var mouse = new Point(_hoverX, _hoverY);
        int left = _inner.Left, right = _inner.Right;

        // Tiêu đề và một dòng cho biết cách dùng (hoặc cảnh báo không phải host)
        Utility.drawTextWithShadow(b, Fit(Loc.T("Stardew Valley Guard: cài đặt", "Stardew Valley Guard: settings"), _inner.Width, Game1.dialogueFont), Game1.dialogueFont,
            new Vector2(left, _inner.Top), Game1.textColor);
        string usage = _isHost
            ? Loc.T("Bấm trái vào nút để đổi giá trị, bấm vào con số để gõ số (Enter xác nhận). Bấm phải hoặc giữ Shift: bước lớn. Q/E: đổi tab. Esc: đóng không lưu. Xong thì bấm Lưu.", "Left-click a button to change the value, click a number to type it (Enter confirms). Right-click or hold Shift for big steps. Q/E: switch tab. Esc: close without saving. Press Save when done.")
            : Loc.T("Bạn không phải host của ván này: cài đặt chỉ được lưu, không có tác dụng ở ván này.", "You are not the host of this game: settings are only saved, they have no effect in this game.");
        var usageLines = _usageLines == 0 ? new List<string>() : WrapLines(usage, _inner.Width, Game1.smallFont, _usageLines);
        for (int k = 0; k < usageLines.Count; k++)
            Utility.drawTextWithShadow(b, usageLines[k], Game1.smallFont, new Vector2(left, _inner.Top + _titleH + 4 + k * _lineH), _isHost ? Ink : Color.DarkRed);

        // Thanh tab
        int tabY = _inner.Top + _titleH + 4 + _usageLines * _lineH + Gap;
        int tabW = (_inner.Width - TabGap * (_tabs.Length - 1)) / _tabs.Length;
        for (int t = 0; t < _tabs.Length; t++)
        {
            var r = new Rectangle(left + t * (tabW + TabGap), tabY, tabW, TabHeight);
            bool active = t == _tab;
            string label = Loc.Tr(_tabs[t]);
            DrawButton(b, r, label, mouse, active ? new Color(255, 225, 150) : new Color(210, 200, 190));
            if (active) b.Draw(Game1.staminaRect, new Rectangle(r.X + 8, r.Bottom - 6, r.Width - 16, 4), Brown);
            if (TabHasUnsaved(_tabs[t])) b.Draw(Game1.staminaRect, new Rectangle(r.Right - 22, r.Y + (TabHeight - 10) / 2, 10, 10), Orange);   // chấm nhỏ: có thay đổi chưa lưu
            _hits.Add(new Hit(r, HitKind.Tab, t));
        }

        // Danh sách dòng của tab đang chọn
        int listTop = tabY + TabHeight + Gap;
        int rowsRight = _rowsRight, scrollX = _scrollX, controlLeft = _controlLeft, controlWidth = _controlW, resetW = ResetW;
        int hoverIdx = -1;

        int shown = IsLogTab ? 0 : Math.Min(_visibleRows, _rows.Count - First);
        for (int i = 0; i < shown; i++)
        {
            int idx = _rows[First + i];
            var d = _all[idx];
            var row = new Rectangle(left, listTop + i * RowHeight, rowsRight - left, RowHeight);
            if (row.Contains(mouse) && d.Kind is OptionKind.Bool or OptionKind.Number or OptionKind.Choice) hoverIdx = idx;

            if (d.Kind == OptionKind.Section)
            {
                string title = Fit(d.Text, row.Width, Game1.smallFont);
                float th = Game1.smallFont.MeasureString(title).Y;
                Utility.drawTextWithShadow(b, title, Game1.smallFont, new Vector2(row.X + 4, row.Bottom - 8 - th), Brown);
                b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Bottom - 6, row.Width, 3), Brown * 0.5f);
                continue;
            }

            if (idx == _selected) b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y + 2, row.Width, row.Height - 4), new Color(255, 225, 150) * 0.35f);
            else if (row.Contains(mouse)) b.Draw(Game1.staminaRect, new Rectangle(row.X, row.Y + 2, row.Width, row.Height - 4), Color.White * 0.25f);

            if (idx == _confirmIdx)
            {
                // Đang chờ bấm lần hai để bật tính năng thử nghiệm: nền đỏ nhạt và viền đỏ quanh dòng
                var box = new Rectangle(row.X, row.Y + 2, row.Width, row.Height - 4);
                b.Draw(Game1.staminaRect, box, new Color(220, 60, 50) * 0.22f);
                var red = new Color(190, 30, 30);
                b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, box.Width, 3), red);
                b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Bottom - 3, box.Width, 3), red);
                b.Draw(Game1.staminaRect, new Rectangle(box.X, box.Y, 3, box.Height), red);
                b.Draw(Game1.staminaRect, new Rectangle(box.Right - 3, box.Y, 3, box.Height), red);
            }

            bool changed = DiffersFromDefault(idx);
            var control = new Rectangle(controlLeft, row.Y + 8, controlWidth, RowHeight - 16);

            // Chấm cam: khác mặc định
            if (changed) b.Draw(Game1.staminaRect, new Rectangle(row.X + 8, row.Y + RowHeight / 2 - 4, 8, 8), Orange);
            Color labelColor = d.Danger && d.Kind == OptionKind.Bool && d.GetBool!() ? Color.DarkRed : Game1.textColor;
            var labelLines = WrapLines(d.Text, _labelW, Game1.smallFont, 2);
            float labelTop = row.Y + (RowHeight - labelLines.Count * _lineH) / 2f;
            for (int k = 0; k < labelLines.Count; k++)
                Utility.drawTextWithShadow(b, labelLines[k], Game1.smallFont, new Vector2(row.X + 26, labelTop + k * _lineH), labelColor);

            switch (d.Kind)
            {
                case OptionKind.Bool:
                {
                    bool on = d.GetBool!();
                    Color tint = on ? (d.Danger ? new Color(240, 130, 120) : Green) : new Color(200, 200, 200);
                    if (idx == _confirmIdx) DrawButton(b, control, Loc.T("Bấm lần nữa?", "Click again?"), mouse, new Color(240, 100, 90));
                    else DrawButton(b, control, on ? Loc.T("BẬT", "ON") : Loc.T("TẮT", "OFF"), mouse, tint);
                    _hits.Add(new Hit(control, HitKind.Toggle, idx));
                    break;
                }
                case OptionKind.Number:
                {
                    int bw = 52;
                    var minus = new Rectangle(control.X, control.Y, bw, control.Height);
                    var plus = new Rectangle(control.Right - bw, control.Y, bw, control.Height);
                    DrawButton(b, minus, "-", mouse, Color.White);
                    DrawButton(b, plus, "+", mouse, Color.White);
                    var valueRect = new Rectangle(minus.Right, control.Y, plus.X - minus.Right, control.Height);
                    if (_editIdx == idx)
                    {
                        b.Draw(Game1.staminaRect, valueRect, new Color(255, 250, 235));
                        b.Draw(Game1.staminaRect, new Rectangle(valueRect.X, valueRect.Y, valueRect.Width, 3), Brown);
                        b.Draw(Game1.staminaRect, new Rectangle(valueRect.X, valueRect.Bottom - 3, valueRect.Width, 3), Brown);
                        bool caret = (int)(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / 500) % 2 == 0;
                        DrawTextCentered(b, _editText + (caret ? "|" : " "), Game1.smallFont, valueRect, Game1.textColor);
                    }
                    else
                    {
                        if (valueRect.Contains(mouse)) b.Draw(Game1.staminaRect, valueRect, new Color(255, 235, 190) * 0.6f);
                        DrawTextCentered(b, Show(d.ValueText()), Game1.smallFont, valueRect, Game1.textColor);
                    }
                    _hits.Add(new Hit(valueRect, HitKind.Edit, idx));
                    _hits.Add(new Hit(minus, HitKind.Minus, idx));
                    _hits.Add(new Hit(plus, HitKind.Plus, idx));
                    break;
                }
                case OptionKind.Choice:
                    DrawButton(b, control, "< " + d.ChoiceLabel(d.GetChoice!()) + " >", mouse, new Color(235, 225, 205));
                    _hits.Add(new Hit(control, HitKind.Cycle, idx));
                    break;
            }

            // ↺ trả về mặc định, chỉ hiện khi khác mặc định
            if (changed)
            {
                var rr = new Rectangle(rowsRight - resetW, control.Y, resetW, control.Height);
                DrawButton(b, rr, "Reset", mouse, new Color(255, 215, 150));
                _hits.Add(new Hit(rr, HitKind.ResetRow, idx));
                if (rr.Contains(mouse)) hoverIdx = idx;
            }
        }

        if (IsLogTab) DrawLogList(b, mouse, listTop, left, rowsRight);

        // Cột cuộn
        if (TotalRows > PageRows)
        {
            int btn = ScrollColumnWidth;
            var up = new Rectangle(scrollX, listTop, btn, btn);
            var down = new Rectangle(scrollX, listTop + _visibleRows * RowHeight - btn, btn, btn);
            DrawButton(b, up, "^", mouse, Color.White);
            DrawButton(b, down, "v", mouse, Color.White);
            _hits.Add(new Hit(up, HitKind.ScrollUp, -1));
            _hits.Add(new Hit(down, HitKind.ScrollDown, -1));
            int trackTop = up.Bottom + 6, trackBottom = down.Y - 6;
            int trackHeight = Math.Max(8, trackBottom - trackTop);
            int trackX = scrollX + btn / 2 - 4;
            b.Draw(Game1.staminaRect, new Rectangle(trackX, trackTop, 8, trackHeight), Color.Black * 0.25f);
            int thumbH = Math.Max(24, (int)(trackHeight * ((float)PageRows / TotalRows)));
            int maxFirst = Math.Max(1, TotalRows - PageRows);
            int thumbY = trackTop + (int)((trackHeight - thumbH) * ((float)First / maxFirst));
            b.Draw(Game1.staminaRect, new Rectangle(trackX - 2, thumbY, 12, thumbH), Brown);
        }

        // Thanh gợi ý: luôn hiện, dòng đang rê chuột (hoặc vừa bấm)
        int hintTop = listTop + _visibleRows * RowHeight + Gap;
        var hintBox = new Rectangle(left, hintTop, _inner.Width, HintLines * _lineH + 14);
        b.Draw(Game1.staminaRect, hintBox, Color.Black * 0.12f);
        int show = hoverIdx >= 0 ? hoverIdx : _selected;
        float textW = hintBox.Width - 16;
        void HintLine(string t, int line, Color c) =>
            Utility.drawTextWithShadow(b, t, Game1.smallFont, new Vector2(hintBox.X + 8, hintBox.Y + 6 + line * _lineH), c);
        if (IsLogTab) DrawLogHint(b, hintBox, textW);
        else if (show >= 0 && show < _all.Count)
        {
            var d = _all[show];
            string tip = string.IsNullOrEmpty(d.TipText) ? d.Text : d.TipText;
            if (_confirmIdx == show && d.RiskText != null)
            {
                // Đang chờ bấm lần hai để bật tính năng thử nghiệm: ô gợi ý chỉ hiện câu cảnh báo (đỏ), mô tả quay lại khi bỏ qua.
                var warn = WrapLines(d.RiskText, textW, Game1.smallFont, HintLines);
                for (int k = 0; k < warn.Count; k++) HintLine(warn[k], k, Color.DarkRed);
            }
            else
            {
                var lines = WrapLines(d.Text + ": " + tip, textW, Game1.smallFont, HintLines - 1);
                for (int k = 0; k < lines.Count; k++) HintLine(lines[k], k, Game1.textColor);
                string state = Loc.T("Đang đặt: ", "Current: ") + d.ValueText() + Loc.T("   |   Mặc định: ", "   |   Default: ") + _defaults[show].ValueText() + (DiffersFromDefault(show) ? Loc.T("   (bấm Reset để về mặc định)", "   (press Reset to restore the default)") : Loc.T("   (đang là mặc định)", "   (this is the default)"));
                if (_editIdx == show) state = Loc.T($"Gõ số từ {d.FormatNumber(d.Min)} tới {d.FormatNumber(d.Max)}: Enter xác nhận, Esc hủy", $"Type a number from {d.FormatNumber(d.Min)} to {d.FormatNumber(d.Max)}: Enter confirms, Esc cancels");
                HintLine(Fit(state, textW, Game1.smallFont), lines.Count, Ink);
            }
        }
        else
        {
            string firstLine = TabIntro(_tabs[_tab]);
            var lines = WrapLines(firstLine, textW, Game1.smallFont, 2);
            for (int k = 0; k < lines.Count; k++) HintLine(lines[k], k, Game1.textColor);
            if (_tabs[_tab] == "Phản ứng" && _all.First(o => o.Label == "Bật hủy ngầm").GetBool!())
            {
                var warn = WrapLines(RevertOnWarning, textW, Game1.smallFont, 2);
                for (int k = 0; k < warn.Count; k++) HintLine(warn[k], 2 + k, Color.DarkRed);
            }
        }

        // Nút dưới cùng
        int btnY = _inner.Bottom - ButtonHeight;
        int btnW = _btnW;
        int unsaved = UnsavedCount();
        var reset = new Rectangle(left, btnY, btnW, ButtonHeight);
        var board = new Rectangle(reset.Right + Gap, btnY, btnW, ButtonHeight);
        var save = new Rectangle(right - btnW, btnY, btnW, ButtonHeight);
        var cancel = new Rectangle(save.X - Gap - btnW, btnY, btnW, ButtonHeight);
        DrawButton(b, reset, IsLogTab ? Loc.T("Xóa nhật ký", "Clear log") : Loc.T("Đặt lại tất cả", "Reset all"), mouse, Color.White);
        if (IsLogTab) DrawUndoButton(b, board, mouse);
        else if (_openScoreboard != null) DrawButton(b, board, Loc.T("Bảng điểm", "Scoreboard"), mouse, Color.White);
        DrawButton(b, cancel, Loc.T("Hủy", "Cancel"), mouse, Color.White);
        DrawButton(b, save, unsaved > 0 ? Loc.T($"Lưu ({unsaved})", $"Save ({unsaved})") : Loc.T("Lưu", "Save"), mouse, unsaved > 0 ? Green : new Color(215, 215, 215));
        _hits.Add(new Hit(reset, HitKind.ResetAll, -1));
        if (IsLogTab) _hits.Add(new Hit(board, HitKind.LogUndo, -1));
        else if (_openScoreboard != null) _hits.Add(new Hit(board, HitKind.Scoreboard, -1));
        _hits.Add(new Hit(cancel, HitKind.Cancel, -1));
        _hits.Add(new Hit(save, HitKind.Save, -1));

        drawMouse(b);
    }
}

internal static class KeyConversions
{
    /// <summary>SButton của SMAPI sang Keys của XNA (các phím bàn phím dùng cùng giá trị số).</summary>
    public static Keys ToKeys(this SButton button) =>
        button.TryGetKeyboard(out Keys key) ? key : Keys.None;
}
