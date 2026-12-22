using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValleyGuard.Core;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Ghi nhật ký sự kiện ra <c>event-feed.json</c> trong thư mục mod để tab Nhật ký còn nguyên sau khi tắt và mở lại game. Mỗi ván (SaveId) một lần ghi:
/// file của ván khác bị bỏ qua và ghi đè khi lưu. Chỉ chứa tên người chơi trong game, giờ và câu mô tả; tối đa
/// <see cref="MaxEvents"/> dòng nên file luôn nhỏ. Chỉ host đọc và ghi (máy farmhand dùng chung thư mục mod trong lúc thử không được ghi đè).
/// </summary>
internal sealed class EventStore
{
    public const int MaxEvents = 500;
    private const string FileName = "event-feed.json";

    private sealed class FileData
    {
        public string SaveId { get; set; } = "";
        public DateTime SavedAt { get; set; }
        public List<EventDto> Events { get; set; } = new();
    }

    private readonly IModHelper _helper;
    private readonly IMonitor _monitor;

    public EventStore(IModHelper helper, IMonitor monitor)
    {
        _helper = helper;
        _monitor = monitor;
    }

    public void Save(EventFeed feed, string saveId)
    {
        try
        {
            var events = feed.Export();
            if (events.Count > MaxEvents) events = events.Skip(events.Count - MaxEvents).ToList();
            _helper.Data.WriteJsonFile(FileName, new FileData { SaveId = saveId, SavedAt = DateTime.Now, Events = events });
        }
        catch (Exception ex)
        {
            _monitor.Log($"Không ghi được nhật ký sự kiện: {ex.Message}", LogLevel.Trace);
        }
    }

    /// <summary>Nạp nhật ký đã ghi của đúng ván này vào <paramref name="feed"/> (đang rỗng). Trả về số dòng đã nạp.</summary>
    public int Load(EventFeed feed, string saveId)
    {
        try
        {
            var data = _helper.Data.ReadJsonFile<FileData>(FileName);
            if (data == null || data.SaveId != saveId || data.Events.Count == 0) return 0;
            feed.Import(data.Events.TakeLast(MaxEvents));
            return data.Events.Count;
        }
        catch (Exception ex)
        {
            _monitor.Log($"Không đọc được nhật ký sự kiện: {ex.Message}", LogLevel.Trace);
            return 0;
        }
    }
}
