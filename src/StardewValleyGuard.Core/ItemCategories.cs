using System.Collections.Generic;

namespace StardewValleyGuard.Core;

/// <summary>Nhóm đồ kiếm được ngẫu nhiên khi chơi bình thường (chặt cây, đập đá, hái lượm, thu hoạch, câu cá).</summary>
public static class ItemCategories
{
    private static readonly HashSet<int> Common = new()
    {
        -2,   // đá quý
        -4,   // cá
        -12,  // khoáng sản
        -15,  // kim loại (quặng)
        -16,  // vật liệu xây dựng (gỗ, đá)
        -28,  // đồ rơi từ quái vật
        -75,  // rau
        -79,  // trái cây
        -80,  // hoa
        -81,  // rau rừng
    };

    public static bool IsCommon(int category) => Common.Contains(category);

    /// <summary>Đá quý (-2) và khoáng sản (-12): đồ giá trị cao trong nhóm này không dùng hệ số "đồ kiếm được khi chơi".</summary>
    public static bool IsMineral(int category) => category == -2 || category == -12;

    // Nông sản (rau, trái cây, hoa) thu hoạch được ở mọi nơi có chậu cây, nhà kính, vườn, nên không giới hạn theo địa điểm.
    private static readonly HashSet<int> Crops = new() { -75, -79, -80 };

    /// <summary>
    /// Món thuộc nhóm này có thể kiếm được khi chơi ở loại địa điểm này không? Khoáng sản, đá quý, quặng, gỗ đá, cá,
    /// rau rừng, đồ rơi từ quái: chỉ ngoài trời hoặc trong mỏ. Nông sản: mọi nơi. Không biết địa điểm: coi là có.
    /// Đập geode ở chỗ Clint (trong nhà) được xử lý riêng bằng nguồn "geode vừa mất", không qua hàm này.
    /// </summary>
    public static bool CanGatherAt(int category, LocationKind kind)
    {
        if (kind == LocationKind.Unknown || Crops.Contains(category)) return true;
        return kind == LocationKind.Outdoors || kind == LocationKind.Mine;
    }
}
