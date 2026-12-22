using System.Collections.Generic;
using System;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>Phần vẽ chung của các menu của mod: đo chữ, căn giữa, nút bấm, bỏ dấu khi font không hỗ trợ tiếng Việt.</summary>
internal abstract class GuardMenuBase : IClickableMenu
{
    private readonly bool _fontHasVietnamese;

    protected GuardMenuBase() : base(0, 0, 0, 0, showUpperRightCloseButton: false)
    {
        _fontHasVietnamese = FontSupportsVietnamese(Game1.smallFont);
    }

    private static bool FontSupportsVietnamese(SpriteFont font)
    {
        try { return "ạếờữđ".All(c => font.Characters.Contains(c)); }
        catch { return false; }
    }

    /// <summary>Font của game không có chữ có dấu tiếng Việt (khi chưa cài mod Việt hóa) thì bỏ dấu để không hiện ô vuông.</summary>
    protected string Show(string s) => _fontHasVietnamese ? s : MenuHelpers.StripDiacritics(s);

    /// <summary>Chiều cao một dòng chữ theo kích thước đo của font (chữ có dấu cao hơn chữ không dấu nên đo bằng mẫu có dấu).</summary>
    protected static int TextHeight(SpriteFont font) => (int)Math.Ceiling(font.MeasureString("Ág").Y);

    protected string Fit(string text, float maxWidth, SpriteFont font)
    {
        text = Show(text);
        if (font.MeasureString(text).X <= maxWidth) return text;
        while (text.Length > 1 && font.MeasureString(text + "...").X > maxWidth) text = text[..^1];
        return text + "...";
    }

    /// <summary>Vẽ chữ căn giữa theo chiều dọc trong hình chữ nhật, dùng kích thước đo của chính chuỗi đó.</summary>
    protected void DrawTextVCentered(SpriteBatch b, string text, SpriteFont font, int x, Rectangle area, Color color)
    {
        float h = font.MeasureString(text).Y;
        Utility.drawTextWithShadow(b, text, font, new Vector2(x, area.Y + (area.Height - h) / 2f), color);
    }

    protected void DrawTextCentered(SpriteBatch b, string text, SpriteFont font, Rectangle area, Color color)
    {
        var size = font.MeasureString(text);
        Utility.drawTextWithShadow(b, text, font,
            new Vector2(area.X + (area.Width - size.X) / 2f, area.Y + (area.Height - size.Y) / 2f), color);
    }

    protected void DrawButton(SpriteBatch b, Rectangle r, string text, Point mouse, Color tint)
    {
        bool hover = r.Contains(mouse);
        IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(403, 373, 9, 9), r.X, r.Y, r.Width, r.Height,
            hover ? Color.Wheat : tint, 4f, drawShadow: false);
        DrawTextCentered(b, Fit(text, r.Width - 16, Game1.smallFont), Game1.smallFont, r, Game1.textColor);
    }


    /// <summary>Ngắt chữ thành nhiều dòng theo bề rộng thật của font. Quá <paramref name="maxLines"/> dòng thì dòng cuối rút gọn bằng "...".</summary>
    protected List<string> WrapLines(string text, float maxWidth, SpriteFont font, int maxLines)
    {
        text = Show(text);
        var lines = new List<string>();
        string cur = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string tryLine = cur.Length == 0 ? word : cur + " " + word;
            if (cur.Length > 0 && font.MeasureString(tryLine).X > maxWidth) { lines.Add(cur); cur = word; }
            else cur = tryLine;
        }
        if (cur.Length > 0) lines.Add(cur);
        if (lines.Count > maxLines)
        {
            string last = string.Join(" ", lines.Skip(maxLines - 1));
            lines = lines.Take(maxLines - 1).ToList();
            lines.Add(Fit(last, maxWidth, font));
        }
        return lines;
    }

    /// <summary>Ngắt dòng gợi ý dài để khung gợi ý không tràn màn hình.</summary>
    protected static string Wrap(string text)
    {
        const int max = 56;
        var sb = new StringBuilder();
        int line = 0;
        foreach (var word in text.Split(' '))
        {
            if (line + word.Length > max) { sb.Append('\n'); line = 0; }
            else if (sb.Length > 0 && line > 0) { sb.Append(' '); line++; }
            sb.Append(word);
            line += word.Length;
        }
        return sb.ToString();
    }
}
