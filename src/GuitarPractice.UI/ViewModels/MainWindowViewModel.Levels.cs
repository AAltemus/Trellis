using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarPractice.Domain;
using GuitarPractice.Infrastructure;

namespace GuitarPractice.App.ViewModels;

/// <summary>An entry of the library's level filter; <see cref="Level"/> null = all levels.</summary>
public sealed record LevelOption(ExerciseLevel? Level, string Label)
{
    public override string ToString() => Label;
}

/// <summary>A preset as the views list it: the first-start card's buttons and the "Start from a preset…" list.</summary>
public sealed partial class PresetOptionViewModel(MainWindowViewModel main, RoutinePreset preset)
{
    public RoutinePreset Preset { get; } = preset;
    public string Name => Preset.Name;
    public string Summary => Preset.Summary;
    public string MinutesText => $"{Preset.MinutesPerDay} min a day to start";

    /// <summary>First start: set the routine up from this preset (minutes included).</summary>
    [RelayCommand]
    private void Choose() => main.ChooseStarter(Preset);

    /// <summary>Later: ask before replacing the routine's built-in exercises with this preset.</summary>
    [RelayCommand]
    private void Pick() => main.PickPreset(Preset);
}

/// <summary>
/// AppSettings key "starter": <paramref name="Pending"/> = the first-start "pick a starting routine" card is still
/// waiting for an answer. Written only when the routine is created, so installs that already had a routine never see it.
/// </summary>
public sealed record StarterSettings(bool Pending = false);

/// <summary>Difficulty levels: the library filter, the first-start routine choice and "Start from a preset…".</summary>
public sealed partial class MainWindowViewModel
{
    public const string StarterSettingsKey = "starter";

    public static IReadOnlyList<LevelOption> LevelOptions { get; } =
    [
        new(null, "All levels"),
        new(ExerciseLevel.Beginner, "Beginner"),
        new(ExerciseLevel.Intermediate, "Intermediate"),
        new(ExerciseLevel.Advanced, "Advanced"),
    ];

    /// <summary>The library shows only this level's built-ins (plus the user's own items and songs); remembered.</summary>
    [ObservableProperty]
    private LevelOption _levelFilter = LevelOptions[0];

    partial void OnLevelFilterChanged(LevelOption value)
    {
        foreach (var category in Categories) category.RefreshShown();
        OnPropertyChanged(nameof(IsFiltered));
        SaveLayout();
    }

    public bool IsFiltered => LevelFilter.Level is not null;

    /// <summary>
    /// Library search (2026-12-09; for views that offer a search field): matches an item's name, its category or its details (a
    /// song's artist), any level, ignoring case. Not remembered. While it's set the view lists <see cref="SearchResults"/>
    /// instead of the categories, so nothing gets expanded or collapsed by searching.
    /// </summary>
    [ObservableProperty]
    private string _librarySearch = "";

    partial void OnLibrarySearchChanged(string value) => RefreshSearch();

    public bool IsSearching => !string.IsNullOrWhiteSpace(LibrarySearch);

    public IReadOnlyList<SubcategoryViewModel> SearchResults { get; private set; } = [];

    /// <summary>Re-reads <see cref="SearchResults"/> (also after the library changes while a search is on).</summary>
    internal void RefreshSearch()
    {
        var text = LibrarySearch.Trim();
        SearchResults = text.Length == 0
            ? []
            : Categories.SelectMany(c => c.Subcategories).Where(s => s.Matches(text)).ToList();
        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(SearchResults));
    }

    [RelayCommand]
    private void ClearSearch() => LibrarySearch = "";

    private IReadOnlyList<PresetOptionViewModel>? _presets;

    public IReadOnlyList<PresetOptionViewModel> Presets => _presets ??= RoutinePresets.All.Select(p => new PresetOptionViewModel(this, p)).ToList();

    // ---- First start: "How long have you been playing?" ----

    /// <summary>The first-start card: pick Beginner / Intermediate / Advanced, or keep the sample routine.</summary>
    [ObservableProperty]
    private bool _isChoosingStarter;

    private void InitializeStarter(bool firstStart)
    {
        if (firstStart) _settingsStore.Set(StarterSettingsKey, new StarterSettings(Pending: true));
        IsChoosingStarter = _settingsStore.Get<StarterSettings>(StarterSettingsKey)?.Pending == true;
    }

    internal void ChooseStarter(RoutinePreset preset)
    {
        ApplyPreset(preset, setMinutes: true);
        CloseStarter();
    }

    [RelayCommand]
    private void KeepSampleRoutine() => CloseStarter();

    private void CloseStarter()
    {
        IsChoosingStarter = false;
        _settingsStore.Set(StarterSettingsKey, new StarterSettings(Pending: false));
    }

    // ---- Later: "Start from a preset…" (asks first) ----

    /// <summary>The three presets are listed under the button.</summary>
    [ObservableProperty]
    private bool _isPickingPreset;

    /// <summary>The preset waiting for "Replace / Cancel".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConfirmingPreset), nameof(PresetConfirmText))]
    private RoutinePreset? _confirmingPreset;

    public bool IsConfirmingPreset => ConfirmingPreset is not null;

    public string PresetConfirmText => ConfirmingPreset is not { } preset ? "" :
        $"Replace the built-in exercises in your routine with the {preset.Name} set ({preset.Items.Count} items)? " +
        "Your own items, songs and minutes per day stay. Practice time and progress are kept. " +
        $"The library then shows {preset.Name.ToLowerInvariant()} exercises.";

    [RelayCommand]
    private void TogglePresets()
    {
        IsPickingPreset = !IsPickingPreset;
        ConfirmingPreset = null;
    }

    internal void PickPreset(RoutinePreset preset) => ConfirmingPreset = preset;

    [RelayCommand]
    private void ConfirmPreset()
    {
        if (ConfirmingPreset is not { } preset) return;
        ApplyPreset(preset, setMinutes: false);
        ConfirmingPreset = null;
        IsPickingPreset = false;
    }

    [RelayCommand]
    private void CancelPreset()
    {
        ConfirmingPreset = null;
        IsPickingPreset = false;
    }

    /// <summary>
    /// Saves the preset in one go (<see cref="LibraryStore.ApplyPreset"/>), then mirrors it here without saving item by
    /// item: built-in exercises get the preset's weights (0 for the rest), the level filter switches to the preset's
    /// level, categories in use open, the rest close.
    /// </summary>
    private void ApplyPreset(RoutinePreset preset, bool setMinutes)
    {
        var weights = _store.ApplyPreset(_routineId, preset, setMinutes);
        _loading = true;
        try
        {
            foreach (var s in AllSubcategories.Where(s => s.IsBuiltInExercise))
                s.Weight = weights.GetValueOrDefault(s.Id);
            if (setMinutes)
            {
                foreach (var day in DayBudgets) day.Minutes = preset.MinutesPerDay;
                EveryDayMinutes = preset.MinutesPerDay;
            }
        }
        finally
        {
            _loading = false;
        }
        // The library shows the chosen level from now on (routine items show under any filter); saved with the layout.
        LevelFilter = LevelOptions.First(o => o.Level == preset.Level);
        foreach (var category in Categories)
        {
            category.RefreshShown();
            category.IsExpanded = category.Subcategories.Any(s => s.WeightValue > 0) || (category.IsSongs && category.Subcategories.Count > 0);
        }
        OnPropertyChanged(nameof(DailyTotalSummary));
        Regenerate();
    }
}
