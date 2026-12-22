using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>
/// Ngôn ngữ hiển thị. Mã nguồn viết sẵn tiếng Việt; khi <see cref="English"/> bật thì chữ hiện cho người chơi đổi sang tiếng Anh.
/// Hai cách dùng: <see cref="T"/> (đưa cả hai câu tại chỗ, dùng cho câu có số liệu) và <see cref="Tr"/> (tra bảng theo câu tiếng Việt, dùng cho chữ cố định như menu).
/// Mặc định tiếng Việt, nên test và log không đổi.
/// </summary>
public static class Loc
{
    public static bool English { get; set; }

    public static string T(string vi, string en) => English ? en : vi;

    private static readonly Dictionary<string, string> Table = new();

    public static void Add(string vi, string en) => Table[vi] = en;

    /// <summary>Tra bảng; không có bản tiếng Anh thì giữ nguyên.</summary>
    public static string Tr(string vi) => English && Table.TryGetValue(vi, out var en) ? en : vi;
}
