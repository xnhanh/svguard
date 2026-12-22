using System;
using System.Globalization;
using System.Text;

namespace StardewValleyGuard.Core;

/// <summary>Phần tính toán thuần của menu cài đặt (tách khỏi code vẽ để test được).</summary>
public static class MenuHelpers
{
    /// <summary>Đổi số theo bước (×10 khi <paramref name="big"/>), giữ trong khoảng và làm tròn để tránh sai số (0,1 + 0,1 + 0,1).</summary>
    public static double Nudge(double current, int direction, double step, double min, double max, bool big)
    {
        double v = Math.Clamp(current + Math.Sign(direction) * step * (big ? 10 : 1), min, max);
        return Math.Round(v, 4);
    }

    /// <summary>
    /// Thêm một ký tự gõ tay vào ô số: chỉ nhận chữ số, một dấu chấm thập phân (nếu cho phép số lẻ) và dấu trừ ở đầu (nếu khoảng cho phép số âm). Ký tự khác bị bỏ.
    /// </summary>
    public static string TypeChar(string text, char c, bool allowDecimal, bool allowNegative, int maxLength = 12)
    {
        if (text.Length >= maxLength) return text;
        if (char.IsDigit(c)) return text + c;
        if ((c == '.' || c == ',') && allowDecimal && !text.Contains('.') && text.Length > 0 && text != "-") return text + '.';
        if (c == '-' && allowNegative && text.Length == 0) return "-";
        return text;
    }

    /// <summary>Đổi chữ đã gõ thành số, kẹp trong [min, max] (làm tròn nếu số nguyên). Rỗng hay chỉ có dấu thì trả về false (giữ giá trị cũ).</summary>
    public static bool TryParseTyped(string text, double min, double max, bool isInt, out double value)
    {
        value = 0;
        if (text.Length == 0 || text == "-" || text.EndsWith('.') && text.Length == 1) return false;
        if (!double.TryParse(text.TrimEnd('.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return false;
        v = Math.Clamp(v, min, max);
        value = isInt ? Math.Round(v) : Math.Round(v, 4);
        return true;
    }

    /// <summary>Chỉ số kế tiếp trong danh sách lựa chọn, quay vòng. Giá trị hiện tại không có trong danh sách thì tính từ đầu.</summary>
    public static int NextIndex(int count, int current, int direction)
    {
        if (count <= 0) return 0;
        if (current < 0 || current >= count) current = 0;
        return ((current + Math.Sign(direction)) % count + count) % count;
    }

    /// <summary>Bỏ dấu tiếng Việt để hiện được bằng font không có chữ có dấu (đ thành d).</summary>
    public static string StripDiacritics(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c == 'đ' ? 'd' : c == 'Đ' ? 'D' : c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
