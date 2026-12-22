using System;
using StardewModdingAPI;

namespace StardewValleyGuard.Mod;

/// <summary>
/// Đăng ký các tùy chọn vào Generic Mod Config Menu nếu người chơi có cài (phụ thuộc tùy chọn). Dùng chung lược đồ với menu tự vẽ
/// (<see cref="ConfigSchema"/>). Menu tự vẽ (phím ` hoặc ~) không cần GMCM.
/// </summary>
internal sealed class ConfigMenu
{
    public const string GmcmId = "spacechase0.GenericModConfigMenu";

    private readonly IModHelper _helper;
    private readonly IManifest _manifest;
    private readonly Func<ModConfig> _config;
    private readonly Action _afterSave;
    private IGenericModConfigMenuApi? _api;

    public bool Available => _api != null;
    public bool Registered { get; private set; }

    public ConfigMenu(IModHelper helper, IManifest manifest, Func<ModConfig> config, Action afterSave)
    {
        _helper = helper;
        _manifest = manifest;
        _config = config;
        _afterSave = afterSave;
    }

    public bool TryConnect()
    {
        _api = _helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(GmcmId);
        return _api != null;
    }

    public void Register()
    {
        if (_api == null || Registered) return;
        var api = _api;
        var m = _manifest;
        api.Register(m, reset: () => _config().CopyFrom(new ModConfig()), save: _afterSave);
        api.AddParagraph(m, () => "Chỉ có tác dụng trên máy host: máy farmhand không theo dõi gì. Bấm Lưu để áp dụng ngay. Bật/tắt luật chỉ làm mới sổ cái và điểm của ván đang chơi.");

        foreach (var d in ConfigSchema.Build(_config))
        {
            var o = d;
            Func<string>? tip = string.IsNullOrEmpty(o.Tip) ? null : () => o.Tip;
            switch (o.Kind)
            {
                case OptionKind.Section: api.AddSectionTitle(m, () => o.Label); break;
                case OptionKind.Paragraph: api.AddParagraph(m, () => o.Label); break;
                case OptionKind.Bool: api.AddBoolOption(m, o.GetBool!, o.SetBool!, () => o.Label, tip); break;
                case OptionKind.Number when o.IsInt:
                    api.AddNumberOption(m, () => (int)o.GetNum!(), v => o.SetNum!(v), () => o.Label, tip, (int)o.Min, (int)o.Max, (int)o.Step);
                    break;
                case OptionKind.Number:
                    api.AddNumberOption(m, () => (float)o.GetNum!(), v => o.SetNum!(v), () => o.Label, tip, (float)o.Min, (float)o.Max, (float)o.Step);
                    break;
                case OptionKind.Choice:
                    api.AddTextOption(m, o.GetChoice!, o.SetChoice!, () => o.Label, tip, o.Choices, o.ChoiceLabel);
                    break;
            }
        }
        Registered = true;
    }

    public void Unregister()
    {
        if (_api == null || !Registered) return;
        _api.Unregister(_manifest);
        Registered = false;
    }
}
