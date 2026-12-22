using System;
using System.Globalization;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>Chọn ngôn ngữ hiển thị và đăng ký các chữ cố định có bản tiếng Anh (tra bằng <see cref="Loc.Tr"/>).</summary>
internal static class MenuTexts
{
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        // Tên tab (Tab là định danh tiếng Việt)
        Loc.Add("Cơ bản", "Basics"); Loc.Add("Luật", "Rules"); Loc.Add("Phản ứng", "Reactions"); Loc.Add("Nâng cao", "Advanced"); Loc.Add("Nhật ký", "Log");
        // Loại sự kiện trong nhật ký
        Loc.Add(EventCategory.Caught, "Caught"); Loc.Add(EventCategory.Action, "Reactions"); Loc.Add(EventCategory.System, "System");
        Loc.Add("cây lớn giữa ngày", "mid-day crop growth"); Loc.Add("ô đất được tưới giữa ngày", "soil tiles watered mid-day");
    }

    /// <summary>Tự động: tiếng Việt nếu Windows hoặc game đang dùng tiếng Việt, ngoài ra tiếng Anh.</summary>
    public static void Apply(UiLanguage language)
    {
        Register();
        bool vi = language switch
        {
            UiLanguage.Vietnamese => true,
            UiLanguage.English => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("vi", StringComparison.OrdinalIgnoreCase)
                 || (LocalizedContentManager.CurrentLanguageString ?? "").StartsWith("vi", StringComparison.OrdinalIgnoreCase),
        };
        Loc.English = !vi;
    }
}
