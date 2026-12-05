using CommunityToolkit.Mvvm.ComponentModel;

namespace GuitarPractice.App.ViewModels;

/// <summary>
/// Which collapsible sections are open; remembered between sessions (AppSettings key "layout").
/// <paramref name="CategoriesExpanded"/>: the library's category sections by category ID, as last seen (archived ones
/// keep their entry). A category with no entry (never saved, or added since) opens as before: Songs and categories with
/// a weighted item open, the rest closed. Null in settings saved before 2026-11-29.
/// <paramref name="LevelFilter"/>: the library's level filter (null = all levels; 2026-12-05).
/// </summary>
public sealed record LayoutSettings(
    bool LogExpanded = true,
    bool LibraryExpanded = true,
    Dictionary<int, bool>? CategoriesExpanded = null,
    Domain.ExerciseLevel? LevelFilter = null);

public sealed partial class MainWindowViewModel
{
    public const string LayoutSettingsKey = "layout";

    private bool _layoutLoaded;
    private Dictionary<int, bool> _categoriesExpanded = [];

    /// <summary>The "Log for &lt;day&gt;" section under the timer.</summary>
    [ObservableProperty]
    private bool _isLogExpanded = true;

    /// <summary>The library tree in the routine panel.</summary>
    [ObservableProperty]
    private bool _isLibraryExpanded = true;

    private void LoadLayout()
    {
        var saved = _settingsStore.Get<LayoutSettings>(LayoutSettingsKey) ?? new LayoutSettings();
        IsLogExpanded = saved.LogExpanded;
        IsLibraryExpanded = saved.LibraryExpanded;
        _categoriesExpanded = saved.CategoriesExpanded is { } map ? new Dictionary<int, bool>(map) : [];
        LevelFilter = LevelOptions.FirstOrDefault(o => o.Level == saved.LevelFilter) ?? LevelOptions[0]; // before _layoutLoaded: no save
        _layoutLoaded = true;
    }

    /// <summary>The saved state of a category's section, or null to use the default.</summary>
    internal bool? SavedCategoryExpanded(int categoryId) =>
        _categoriesExpanded.TryGetValue(categoryId, out var expanded) ? expanded : null;

    /// <summary>A category's section opened or closed (by the user, or by Add/Restore): remember it.</summary>
    internal void OnCategoryExpandedChanged(int categoryId, bool expanded)
    {
        if (_categoriesExpanded.TryGetValue(categoryId, out var was) && was == expanded) return;
        _categoriesExpanded[categoryId] = expanded;
        if (!_loading) SaveLayout();
    }

    partial void OnIsLogExpandedChanged(bool value) => SaveLayout();

    partial void OnIsLibraryExpandedChanged(bool value) => SaveLayout();

    private void SaveLayout()
    {
        if (!_layoutLoaded) return;
        _settingsStore.Set(LayoutSettingsKey, new LayoutSettings(IsLogExpanded, IsLibraryExpanded, new Dictionary<int, bool>(_categoriesExpanded), LevelFilter.Level));
    }
}
