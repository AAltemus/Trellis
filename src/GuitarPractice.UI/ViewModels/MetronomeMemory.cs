using GuitarPractice.Audio;
using GuitarPractice.Infrastructure;

namespace GuitarPractice.App.ViewModels;

/// <summary>
/// Settings → Metronome → "Remember the metronome for each exercise" (AppSettings "metronomeByItem"): the switch (default
/// on since 2026-12-16) and the metronome settings last used with each practice item, by subcategory id. Turning it off keeps what was
/// saved, so turning it back on brings those back.
/// </summary>
public sealed record MetronomeByItem(bool Enabled = true, IReadOnlyDictionary<int, MetronomeSettings>? Items = null)
{
    public const string SettingsKey = "metronomeByItem";
}

/// <summary>Reads and writes <see cref="MetronomeByItem"/>. Each write reads the stored value first, so the switch and the items never overwrite each other.</summary>
public sealed class MetronomeMemory(SettingsStore settings)
{
    public bool Enabled
    {
        get => Load().Enabled;
        set => settings.Set(MetronomeByItem.SettingsKey, Load() with { Enabled = value });
    }

    /// <summary>The settings last used with this practice item, or null when there are none yet.</summary>
    public MetronomeSettings? For(int subcategoryId) =>
        Load().Items is { } items && items.TryGetValue(subcategoryId, out var saved) && saved is not null ? saved.Normalized() : null;

    public void Remember(int subcategoryId, MetronomeSettings value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var stored = Load();
        var items = stored.Items is null ? new Dictionary<int, MetronomeSettings>() : new Dictionary<int, MetronomeSettings>(stored.Items);
        items[subcategoryId] = value;
        settings.Set(MetronomeByItem.SettingsKey, stored with { Items = items });
    }

    private MetronomeByItem Load() => settings.Get<MetronomeByItem>(MetronomeByItem.SettingsKey) ?? new MetronomeByItem();
}
