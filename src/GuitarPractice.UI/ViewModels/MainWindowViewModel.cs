using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarPractice.Audio;
using GuitarPractice.Domain;
using GuitarPractice.Domain.Planning;
using GuitarPractice.Infrastructure;

namespace GuitarPractice.App.ViewModels;

/// <summary>
/// Library + routine editor with a live week and a practice session runner (see MainWindowViewModel.Session.cs).
/// Every change is saved immediately and the plan regenerates (the planner is pure and takes milliseconds).
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly LibraryStore _store;
    private readonly PracticeLogStore _logStore;
    private readonly WeekStore _weekStore;
    private readonly INotificationSound _sound;
    private readonly TimeProvider _clock;
    private readonly IToolWindows _tools;
    private readonly ProgressStore _progressStore;
    private readonly SettingsStore _settingsStore;
    private readonly int _routineId;
    private bool _loading; // construction, or a preset being applied: weight/day changes don't save one by one
    private DateOnly _weekStart; // the displayed week (see MainWindowViewModel.Navigation.cs)
    private readonly Dictionary<PracticeKey, PracticeState> _progress;
    private int _seed;

    public ObservableCollection<CategoryViewModel> Categories { get; } = [];
    public ObservableCollection<DayViewModel> Days { get; } = [];
    public ObservableCollection<string> Warnings { get; } = [];
    public IReadOnlyList<Tuning> Tunings { get; }

    /// <summary>Monday-first, like the week view.</summary>
    public ObservableCollection<DayBudgetViewModel> DayBudgets { get; } = [];

    /// <summary>Master slider: moving it sets every day to the same minutes.</summary>
    [ObservableProperty]
    private double _everyDayMinutes = 60;

    private bool _settingAllDays;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DailyTotalSummary))]
    private bool _pinnedTimeOnTopOfBudget;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCategoryCommand))]
    private string _newCategoryName = "";

    public MainWindowViewModel(
        LibraryStore store, PracticeLogStore logStore, WeekStore weekStore, INotificationSound sound, TimeProvider clock,
        IToolWindows tools, ProgressStore progressStore, SettingsStore settingsStore, ProgressTracking tracking, TakeLinkStore takeLinks)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(logStore);
        ArgumentNullException.ThrowIfNull(weekStore);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(progressStore);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(tracking);
        ArgumentNullException.ThrowIfNull(takeLinks);
        _takeLinks = takeLinks;
        _takeLinks.Changed += (_, _) => OnPropertyChanged(nameof(RecordButtonText));
        _tracking = tracking;
        _tracking.Changed += (_, _) => RefreshTracked();
        _store = store;
        _logStore = logStore;
        _weekStore = weekStore;
        _sound = sound;
        _clock = clock;
        _tools = tools;
        _progressStore = progressStore;
        _settingsStore = settingsStore;
        LoadLayout();
        // Entries saved from the Progress window update the timer panel's summary line.
        _progressStore.Changed += (_, id) => OnProgressChangedElsewhere(id);
        _loading = true;

        _weekStart = CurrentWeekStart;
        _progress = logStore.Load(_weekStart, _weekStart.AddDays(6));
        InitializeSession();
        InitializeWeeks();

        Tunings = store.LoadTunings();
        var firstStart = !store.HasRoutine();
        var routine = store.GetOrCreateDefaultRoutine();
        _routineId = routine.Id;
        _seed = routine.PlanSeed == 0 ? 1 : routine.PlanSeed;
        var weights = routine.Items.ToDictionary(i => i.SubcategoryId, i => i.Weight);

        var stored = routine.DayBudgets.ToDictionary(b => b.Day, b => b.Minutes);
        foreach (var day in MondayFirst)
            DayBudgets.Add(new DayBudgetViewModel(this, day, stored.GetValueOrDefault(day, 60)));
        EveryDayMinutes = stored.Values.Where(m => m > 0).DefaultIfEmpty(60).Max();
        PinnedTimeOnTopOfBudget = routine.PinnedTimeOnTopOfBudget;

        foreach (var category in store.LoadLibrary())
            Categories.Add(new CategoryViewModel(this, category, weights));
        RefreshRemoved();
        InitializeStarter(firstStart);

        _loading = false;
        Regenerate();
        InitializeDayCheck();
    }

    private static readonly DayOfWeek[] MondayFirst =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    private Dictionary<DayOfWeek, int> BudgetsByDay => DayBudgets.ToDictionary(d => d.Day, d => d.RoundedMinutes);

    private IEnumerable<SubcategoryViewModel> AllSubcategories => Categories.SelectMany(c => c.Subcategories);

    private int PinnedPerDay => AllSubcategories.Where(s => s.IsPinned && s.IsIncluded).Sum(s => s.PinnedMinutes);

    /// <summary>"Week: 6 h 15 min over 6 days (warmup 5 min/day on top)". Rest days get no warmup either.</summary>
    public string DailyTotalSummary
    {
        get
        {
            var practiceDays = DayBudgets.Count(d => d.RoundedMinutes > 0);
            var total = DayBudgets.Sum(d => d.RoundedMinutes) + (PinnedTimeOnTopOfBudget ? PinnedPerDay * practiceDays : 0);
            var week = total >= 60 ? $"{total / 60} h {total % 60:00} min" : $"{total} min";
            var warmup = PinnedPerDay == 0 ? "no warmup"
                : PinnedTimeOnTopOfBudget ? $"warmup {PinnedPerDay} min/day on top" : $"warmup {PinnedPerDay} min/day included";
            return practiceDays == 0
                ? "Every day is a rest day: set some minutes to get a plan."
                : $"Week: {week} over {practiceDays} day{(practiceDays == 1 ? "" : "s")} ({warmup})";
        }
    }

    partial void OnEveryDayMinutesChanged(double value)
    {
        if (_loading) return;
        _settingAllDays = true;
        try
        {
            foreach (var day in DayBudgets) day.Minutes = value;
        }
        finally
        {
            _settingAllDays = false;
        }
        SettingsChanged();
    }

    internal void OnDayBudgetChanged(DayBudgetViewModel day)
    {
        if (_loading || _settingAllDays) return;
        SettingsChanged();
    }

    partial void OnPinnedTimeOnTopOfBudgetChanged(bool value) => SettingsChanged();

    private void SettingsChanged()
    {
        if (_loading) return;
        OnPropertyChanged(nameof(DailyTotalSummary));
        _store.SaveSettings(_routineId, BudgetsByDay, PinnedTimeOnTopOfBudget);
        ReplanWhileSliding();
    }

    private bool CanReshuffle() => !IsLocked;

    [RelayCommand(CanExecute = nameof(CanReshuffle))]
    private void Reshuffle()
    {
        _seed = Random.Shared.Next(1, int.MaxValue);
        _store.SaveSeed(_routineId, _seed);
        Regenerate();
    }

    // ---- Tools ----

    [RelayCommand]
    private void OpenMetronome() => _tools.ShowMetronome();

    [RelayCommand]
    private void OpenTuner() => _tools.ShowTuner();

    [RelayCommand]
    private void OpenRecorder() => _tools.ShowRecorder();

    [RelayCommand]
    private void OpenEarTrainer() => _tools.ShowEarTrainer();

    [RelayCommand]
    private void OpenRhythmTrainer() => _tools.ShowRhythmTrainer();

    [RelayCommand]
    private void OpenSettings() => _tools.ShowSettings();

    [RelayCommand]
    private void OpenMidiPlayer() => _tools.ShowMidiPlayer();

    private bool CanAddCategory() => !string.IsNullOrWhiteSpace(NewCategoryName);

    [RelayCommand(CanExecute = nameof(CanAddCategory))]
    private void AddCategory()
    {
        var category = _store.AddCategory(NewCategoryName);
        var vm = new CategoryViewModel(this, category, new Dictionary<int, int>()) { IsExpanded = true };
        // Keep Songs/Improv/Composition ordering intact: insert by sort order.
        var index = Categories.TakeWhile(c => c.SortOrder <= category.SortOrder).Count();
        Categories.Insert(index, vm);
        NewCategoryName = "";
    }

    // ---- Called by child view models ----

    internal void OnWeightChanged(SubcategoryViewModel subcategory)
    {
        if (_loading) return;
        _store.SetWeight(_routineId, subcategory.Id, subcategory.WeightValue);
        subcategory.Owner.RefreshSummary();
        OnPropertyChanged(nameof(DailyTotalSummary));
        ReplanWhileSliding();
    }

    internal SubcategoryViewModel AddSubcategory(CategoryViewModel category, string name, SongDetails? song)
    {
        var entity = _store.AddSubcategory(category.Id, name, song);
        var tuningName = song?.TuningId is int id ? Tunings.FirstOrDefault(t => t.Id == id)?.Name : null;
        var vm = new SubcategoryViewModel(this, category, entity, tuningName, weight: 0);
        category.Subcategories.Add(vm);
        vm.Weight = 5; // new items join the routine at a neutral weight; saves + plans
        FinishRedraw(); // not a slider: show it at once
        if (IsSearching) RefreshSearch();
        return vm;
    }

    internal void Delete(SubcategoryViewModel subcategory)
    {
        _store.Archive(subcategory.Id);
        subcategory.Owner.Subcategories.Remove(subcategory);
        RefreshRemoved();
        subcategory.Owner.RefreshSummary();
        OnPropertyChanged(nameof(DailyTotalSummary));
        Regenerate();
    }

    /// <summary>Items removed from the library (soft-deleted), with Restore. History was never touched.</summary>
    public ObservableCollection<RemovedSubcategoryViewModel> RemovedItems { get; } = [];

    [ObservableProperty]
    private bool _hasRemovedItems;

    /// <summary>Categories removed from the library, with Restore (brings back their items too).</summary>
    public ObservableCollection<RemovedCategoryViewModel> RemovedCategories { get; } = [];

    [ObservableProperty]
    private int _removedCount;

    private void RefreshRemoved()
    {
        RemovedItems.Clear();
        foreach (var s in _store.LoadRemoved())
            RemovedItems.Add(new RemovedSubcategoryViewModel(this, s.Id, s.DisplayName, s.Category.Name));
        RemovedCategories.Clear();
        foreach (var c in _store.LoadRemovedCategories())
            RemovedCategories.Add(new RemovedCategoryViewModel(this, c.Id, c.Name, c.Subcategories.Count));
        RemovedCount = RemovedItems.Count + RemovedCategories.Count;
        HasRemovedItems = RemovedCount > 0;
        if (IsSearching) RefreshSearch();
    }

    /// <summary>Removes a category (and its items) from the library and the routine; history is kept.</summary>
    internal void RemoveCategory(CategoryViewModel category)
    {
        _store.ArchiveCategory(category.Id);
        Categories.Remove(category);
        RefreshRemoved();
        OnPropertyChanged(nameof(DailyTotalSummary));
        Regenerate();
    }

    /// <summary>Back into the library in its place, with its items at weight 0 (not in the routine yet).</summary>
    internal void RestoreCategory(RemovedCategoryViewModel removed)
    {
        var entity = _store.RestoreCategory(removed.Id);
        var vm = new CategoryViewModel(this, entity, new Dictionary<int, int>()) { IsExpanded = true };
        var index = Categories.TakeWhile(c => (c.SortOrder, c.Id).CompareTo((entity.SortOrder, entity.Id)) < 0).Count();
        Categories.Insert(index, vm);
        RefreshRemoved();
    }

    /// <summary>Back into its category at weight 0 (in the library, not yet in the routine), in library order.</summary>
    internal void Restore(RemovedSubcategoryViewModel removed)
    {
        var entity = _store.Restore(removed.Id);
        if (Categories.FirstOrDefault(c => c.Id == entity.CategoryId) is { } category)
        {
            var vm = new SubcategoryViewModel(this, category, entity, entity.Tuning?.Name, weight: 0);
            var index = category.Subcategories.TakeWhile(s => (s.SortOrder, s.Id).CompareTo((entity.SortOrder, entity.Id)) < 0).Count();
            category.Subcategories.Insert(index, vm);
            category.RefreshSummary();
            category.IsExpanded = true;
        }
        RefreshRemoved();
    }

    /// <summary>The displayed week's plan request from the routine as it stands in the library panel.</summary>
    private PlanRequest BuildRequest(int seed) => new(
        _weekStart,
        BudgetsByDay,
        AllSubcategories.Where(s => s.WeightValue > 0).Select(s => s.ToSpec()).ToList(),
        new PlannerOptions(PinnedTimeOnTopOfBudget: PinnedTimeOnTopOfBudget),
        seed);

    /// <summary>How long a slider has to rest before the board is drawn again.</summary>
    private static readonly TimeSpan SliderRest = TimeSpan.FromMilliseconds(150);

    private DispatcherTimer? _redraw;

    /// <summary>
    /// A weight or a day's minutes changed. Saving and planning take about a millisecond, drawing the week many times
    /// that, so a dragged slider stuttered: the plan follows every step (Lock week and Save week always use the current
    /// one) and the board is drawn once the slider rests. A locked week doesn't depend on the routine.
    /// </summary>
    private void ReplanWhileSliding()
    {
        if (IsLocked) return;
        Replan();
        RefreshWeekCommands();
        if (_redraw is null)
        {
            _redraw = new DispatcherTimer { Interval = SliderRest };
            _redraw.Tick += (_, _) => FinishRedraw();
        }
        _redraw.Stop();
        _redraw.Start();
    }

    /// <summary>Draws the board now if a slider change is still waiting for it.</summary>
    private void FinishRedraw()
    {
        if (_redraw is { IsEnabled: true }) Regenerate();
    }

    /// <summary>Plans the displayed week from the routine as it stands; returns what's wrong with the routine, if anything.</summary>
    private IReadOnlyList<string> Replan()
    {
        _lastPlan = null;
        _lastRequest = null;
        var request = BuildRequest(_seed);
        var errors = WeeklyPlanner.Validate(request);
        if (errors.Count > 0) return errors;
        _lastPlan = WeeklyPlanner.Generate(request);
        _lastRequest = request;
        return errors;
    }

    private void Regenerate()
    {
        if (_loading) return;
        _redraw?.Stop();
        _boardToday = Today;
        if (IsLocked)
        {
            ShowLockedWeek();
            return;
        }

        var errors = Replan();
        var byId = AllSubcategories.Where(s => s.WeightValue > 0).ToDictionary(s => s.Id);

        Days.Clear();
        Warnings.Clear();

        if (_lastPlan is not { } plan)
        {
            foreach (var error in errors.Distinct()) Warnings.Add(error);
            RelinkSession();
            RefreshWeekCommands();
            return;
        }

        foreach (var w in plan.Warnings)
        {
            Warnings.Add(w.TaskId is int id && byId.TryGetValue(id, out var s)
                ? w.Message.Replace($"Task {id}", s.DisplayName, StringComparison.Ordinal)
                : w.Message);
        }

        var today = Today;
        foreach (var day in plan.Days)
        {
            var badge = PinnedTimeOnTopOfBudget && day.PinnedMinutes > 0 ? $"+{day.PinnedMinutes} warmup" : null;
            var dayVm = new DayViewModel(this, day.Date, day.Date == today, day.IsRestDay, day.TotalMinutes, badge);
            foreach (var e in day.Entries)
            {
                var s = byId[e.TaskId];
                var key = new PracticeKey(day.Date, e.TaskId);
                dayVm.Entries.Add(new EntryViewModel(
                    this, dayVm, key, s.Owner.Name, s.DisplayName, e.Minutes, s.Owner.Brush, _progress.GetValueOrDefault(key),
                    e.Pin != GuitarPractice.Domain.PinMode.None));
            }
            dayVm.RefreshRemaining();
            Days.Add(dayVm);
        }

        RelinkSession();
        RefreshWeekCommands();
    }
}

public sealed partial class CategoryViewModel : ObservableObject
{
    private readonly MainWindowViewModel _owner;

    public CategoryViewModel(MainWindowViewModel owner, Category category, IReadOnlyDictionary<int, int> weights)
    {
        _owner = owner;
        Id = category.Id;
        Name = category.Name;
        SortOrder = category.SortOrder;
        IsSongs = category.Kind == CategoryKind.Songs;
        Brush = Avalonia.Media.Brush.Parse(category.ColorHex ?? "#888888");
        Tunings = owner.Tunings;
        NewSongTuning = Tunings.Count > 0 ? Tunings[0] : null;

        foreach (var s in category.Subcategories)
            Subcategories.Add(new SubcategoryViewModel(owner, this, s, s.Tuning?.Name, weights.GetValueOrDefault(s.Id)));

        RefreshSummary();
        // As left last time (LayoutSettings.CategoriesExpanded); never saved: Songs and in-use categories open.
        IsExpanded = owner.SavedCategoryExpanded(Id) ?? (IsSongs || Subcategories.Any(s => s.WeightValue > 0));
        owner.OnCategoryExpandedChanged(Id, IsExpanded);
    }

    public int Id { get; }
    public string Name { get; }
    public int SortOrder { get; }
    public bool IsSongs { get; }
    public bool IsExercise => !IsSongs;
    public IBrush Brush { get; }
    public IReadOnlyList<Tuning> Tunings { get; }
    public IReadOnlyList<SongStatus> SongStatuses { get; } = Enum.GetValues<SongStatus>();
    public ObservableCollection<SubcategoryViewModel> Subcategories { get; } = [];

    [ObservableProperty]
    private bool _isExpanded;

    partial void OnIsExpandedChanged(bool value) => _owner.OnCategoryExpandedChanged(Id, value);

    [ObservableProperty]
    private string _summary = "";

    // ---- Add subcategory (exercise categories) ----
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddSubcategoryCommand))]
    private string _newSubcategoryName = "";

    // ---- Add song (Songs category) ----
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddSongCommand))]
    private string _newSongTitle = "";

    [ObservableProperty]
    private string _newSongArtist = "";

    [ObservableProperty]
    private Tuning? _newSongTuning;

    [ObservableProperty]
    private SongStatus _newSongStatus = SongStatus.Learning;

    // ---- Remove the whole category (asks first) ----
    [ObservableProperty]
    private bool _isConfirmingRemove;

    public string RemoveConfirmText =>
        $"Remove “{Name}” and its {Subcategories.Count} item{(Subcategories.Count == 1 ? "" : "s")} from the library and your " +
        "routine? Their practice time and progress history are kept, and Removed items → Restore brings it back.";

    [RelayCommand]
    private void Remove()
    {
        if (!IsConfirmingRemove)
        {
            OnPropertyChanged(nameof(RemoveConfirmText));
            IsConfirmingRemove = true;
            return;
        }
        IsConfirmingRemove = false;
        _owner.RemoveCategory(this);
    }

    [RelayCommand]
    private void CancelRemove() => IsConfirmingRemove = false;

    /// <summary>
    /// Shown unless the level filter leaves none of its items: categories without levelled items (the user's own,
    /// Songs) always show, so their Add rows stay reachable.
    /// </summary>
    public bool IsShown => _owner.LevelFilter.Level is null || !Subcategories.Any(s => s.Level is not null) || Subcategories.Any(s => s.IsShown);

    internal void RefreshShown()
    {
        foreach (var s in Subcategories) s.RefreshShown();
        OnPropertyChanged(nameof(IsShown));
        RefreshSummary();
    }

    public void RefreshSummary()
    {
        var selected = Subcategories.Count(s => s.WeightValue > 0);
        var summary = selected == 0
            ? $"{Subcategories.Count} available"
            : $"{selected} of {Subcategories.Count} selected";
        // Filtered by level: say how many of them are showing ("2 advanced · 5 available").
        if (_owner.LevelFilter.Level is { } level && Subcategories.Any(s => s.Level is not null))
            summary = $"{Subcategories.Count(s => s.Level == level)} {level.ToString().ToLowerInvariant()} · {summary}";
        Summary = summary;
    }

    private bool CanAddSubcategory() => !string.IsNullOrWhiteSpace(NewSubcategoryName);

    [RelayCommand(CanExecute = nameof(CanAddSubcategory))]
    private void AddSubcategory()
    {
        _owner.AddSubcategory(this, NewSubcategoryName, song: null);
        NewSubcategoryName = "";
    }

    private bool CanAddSong() => !string.IsNullOrWhiteSpace(NewSongTitle);

    [RelayCommand(CanExecute = nameof(CanAddSong))]
    private void AddSong()
    {
        _owner.AddSubcategory(this, NewSongTitle, new SongDetails(NewSongArtist, NewSongTuning?.Id, NewSongStatus));
        NewSongTitle = "";
        NewSongArtist = "";
        NewSongStatus = SongStatus.Learning;
    }
}

public sealed partial class SubcategoryViewModel : ObservableObject
{
    private readonly MainWindowViewModel _main;
    private readonly Subcategory _entity;

    public SubcategoryViewModel(MainWindowViewModel main, CategoryViewModel owner, Subcategory entity, string? tuningName, int weight)
    {
        _main = main;
        _entity = entity;
        Owner = owner;
        _weight = weight; // backing field: initial load must not trigger a save
        Detail = BuildDetail(entity, tuningName);
        Level = ExerciseLevels.For(entity.Id);
    }

    public CategoryViewModel Owner { get; }
    public int Id => _entity.Id;
    public int SortOrder => _entity.SortOrder;
    public string DisplayName => _entity.DisplayName;
    public int? StartBpm => _entity.StartBpm;
    public int? TargetBpm => _entity.TargetBpm;
    public string? Notes => _entity.Notes;

    /// <summary>What the exercise is, in plain words (built-ins only; see <see cref="ExerciseDescriptions"/>).</summary>
    public string? Description => ExerciseDescriptions.For(_entity.Id);

    /// <summary>The item's practice note under the description ("Practice tip: …"), or alone for the user's own items.</summary>
    public string? PracticeTip => string.IsNullOrWhiteSpace(Notes) ? null : Description is null ? Notes : $"Practice tip: {Notes}";

    public bool HasAbout => Description is not null || PracticeTip is not null;

    /// <summary>Hover text on the name: the description, else the note.</summary>
    public string? AboutTip => Description ?? Notes;

    /// <summary>The ⓘ panel under the name (what it is + practice tip); not remembered.</summary>
    [ObservableProperty]
    private bool _isAboutOpen;

    public string? Detail { get; }

    /// <summary>Beginner / Intermediate / Advanced for built-ins (<see cref="ExerciseLevels"/>); null for the user's own.</summary>
    public ExerciseLevel? Level { get; }

    public string? LevelText => Level?.ToString();

    public bool IsBuiltInExercise => _entity.IsBuiltIn && Owner.IsExercise;

    /// <summary>
    /// Passes the library's level filter. The user's own items, songs and anything in the routine always do (the
    /// Intermediate preset has beginner items). Re-read only on filter changes and presets, so an item whose weight
    /// drops to 0 stays put until then instead of vanishing under the slider.
    /// </summary>
    public bool IsShown => _main.LevelFilter.Level is not { } level || Level is null || Level == level || WeightValue > 0;

    internal void RefreshShown() => OnPropertyChanged(nameof(IsShown));

    /// <summary>The library search (<see cref="MainWindowViewModel.LibrarySearch"/>): name, category or details contain <paramref name="text"/>.</summary>
    public bool Matches(string text) =>
        DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase)
        || Owner.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
        || (Detail?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);

    public bool IsPinned => _entity.Pin != PinMode.None;
    public int PinnedMinutes => _entity.PinnedMinutes ?? _entity.MinSessionMinutes;
    public string PinnedLabel => $"Include · pinned first, {PinnedMinutes} min every practice day";
    public int WeightValue => (int)Math.Round(Weight);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIncluded))]
    [NotifyPropertyChangedFor(nameof(WeightValue))]
    private double _weight;

    /// <summary>Pinned items are on/off; stored as weight 1 (the planner ignores weight for pinned items).</summary>
    public bool IsIncluded
    {
        get => WeightValue > 0;
        set => Weight = value ? 1 : 0;
    }

    partial void OnWeightChanged(double value) => _main.OnWeightChanged(this);

    /// <summary>Removing asks first (the ✕ turns into "Remove? Remove / Cancel"). Built-in and own items alike.</summary>
    [ObservableProperty]
    private bool _isConfirmingDelete;

    /// <summary>
    /// Removes from the library (soft delete, see <see cref="LibraryStore.Archive"/>): gone from the library and the routine;
    /// practice time, progress and past weeks are kept.
    /// </summary>
    [RelayCommand]
    private void Delete()
    {
        if (!IsConfirmingDelete)
        {
            IsConfirmingDelete = true;
            return;
        }
        IsConfirmingDelete = false;
        _main.Delete(this);
    }

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    public PlanTaskSpec ToSpec() => new(
        _entity.Id, Owner.Id, Owner.SortOrder, WeightValue,
        _entity.MinSessionMinutes, _entity.MaxSessionMinutes, _entity.Pin, _entity.PinnedMinutes);

    private static string? BuildDetail(Subcategory s, string? tuningName)
    {
        var parts = new List<string>();
        if (tuningName is not null) parts.Add(tuningName);
        if (s.Status is SongStatus status) parts.Add(status.ToString());
        if (s.StartBpm is int start && s.TargetBpm is int target) parts.Add($"{start}→{target} bpm");
        else if (s.TargetBpm is int only) parts.Add($"target {only} bpm");
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }
}

/// <summary>A category removed from the library: name, how many items it holds, Restore.</summary>
public sealed partial class RemovedCategoryViewModel(MainWindowViewModel main, int id, string name, int itemCount)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public string Detail { get; } = $"category · {itemCount} item{(itemCount == 1 ? "" : "s")}";

    [RelayCommand]
    private void Restore() => main.RestoreCategory(this);
}

/// <summary>An item removed from the library: name, its category, Restore.</summary>
public sealed partial class RemovedSubcategoryViewModel(MainWindowViewModel main, int id, string name, string category)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public string Category { get; } = category;

    [RelayCommand]
    private void Restore() => main.Restore(this);
}
