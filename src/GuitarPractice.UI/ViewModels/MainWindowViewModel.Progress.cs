using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarPractice.Audio;
using GuitarPractice.Domain.Practice;

namespace GuitarPractice.App.ViewModels;

/// <summary>Rating picker entry; null = not rated.</summary>
public sealed record RatingOption(int? Value, string Label)
{
    public static IReadOnlyList<RatingOption> All { get; } =
    [
        new(null, "—"),
        new(1, "1 · rough"),
        new(2, "2"),
        new(3, "3 · ok"),
        new(4, "4"),
        new(5, "5 · clean"),
    ];

    public override string ToString() => Label;
}

/// <summary>
/// "Log for this day" strip under the timer: the exercises played (name, BPM, note value), a 1–5 rating and notes for the selected item's block on the
/// selected item's date, plus a one-line progress summary. Stored by <see cref="Infrastructure.ProgressStore"/>.
/// </summary>
public sealed partial class MainWindowViewModel
{
    /// <summary>The exercises played in the selected block on the selected day.</summary>
    public ExerciseLinesViewModel LogExercises { get; } = new();

    [ObservableProperty]
    private RatingOption? _logRating = RatingOption.All[0];

    [ObservableProperty]
    private string _logNotes = "";

    [ObservableProperty]
    private string _logTitle = "";

    [ObservableProperty]
    private string _progressHint = "";

    [ObservableProperty]
    private string _logStatus = "";

    public IReadOnlyList<RatingOption> RatingOptions { get; } = RatingOption.All; // instance: compiled bindings

    private Infrastructure.PracticeKey? _logKey; // the (day, exercise) the fields are showing

    private SubcategoryViewModel? CurrentExercise =>
        Current is { } entry ? AllSubcategories.FirstOrDefault(s => s.Id == entry.Key.SubcategoryId) : null;

    // ---- Left out of progress tracking (Progress → What's tracked) ----

    private readonly Infrastructure.ProgressTracking _tracking;

    /// <summary>The selected item's block is tracked: the log strip shows (otherwise a one-line note does).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLog), nameof(ShowNotTracked))]
    private bool _isProgressTracked = true;

    public bool ShowLog => HasSelection && IsProgressTracked;
    public bool ShowNotTracked => HasSelection && !IsProgressTracked;

    [ObservableProperty]
    private string _notTrackedText = "";

    private void RefreshTracked()
    {
        var exercise = CurrentExercise;
        IsProgressTracked = exercise is null || _tracking.IsTracked(exercise.Owner.Id, exercise.Id);
        NotTrackedText = exercise is null ? "" : $"Progress isn't tracked for {exercise.Owner.Name} · {exercise.DisplayName} (Progress → What's tracked).";
        SaveLogCommand.NotifyCanExecuteChanged();
        PracticeWithMetronomeCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Called when the selected item changes: shows that day's entry and the exercise's progress.</summary>
    private void LoadProgressLog()
    {
        SaveLogCommand.NotifyCanExecuteChanged();
        PracticeWithMetronomeCommand.NotifyCanExecuteChanged();
        PlayAlongCommand.NotifyCanExecuteChanged();
        RecordForItemCommand.NotifyCanExecuteChanged();
        PracticeRhythmCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(RecordButtonText));
        OnPropertyChanged(nameof(IsRhythmItem));
        OpenProgressCommand.NotifyCanExecuteChanged();
        RefreshTracked();
        if (Current is not { } entry)
        {
            _logKey = null;
            LogTitle = "";
            ProgressHint = "";
            LogStatus = "";
            return;
        }
        if (_logKey == entry.Key) return; // same item re-linked after a regenerate: keep what's being typed
        _logKey = entry.Key;
        _tools.FollowInProgress(entry.Key.SubcategoryId); // an open Progress window follows the board (one-way)
        LogStatus = "";

        var saved = _progressStore.Get(entry.Key.Date, entry.Key.SubcategoryId);
        LogExercises.SetSuggestions(_progressStore.ExerciseNames(entry.Key.SubcategoryId));
        LogExercises.Load(saved?.Exercises.Select(x => new ExerciseLog(x.Name, x.Bpm, x.NoteValue, x.RemovedRun)) ?? []);
        LogRating = RatingOption.All.FirstOrDefault(r => r.Value == saved?.Rating) ?? RatingOption.All[0];
        LogNotes = saved?.Notes ?? "";
        LogTitle = $"Log for {entry.Key.Date:ddd MMM d}";
        RefreshProgressHint();
    }

    private void RefreshProgressHint()
    {
        if (Current is not { } entry)
        {
            ProgressHint = "";
            return;
        }
        var summary = ProgressStats.Summarize(_progressStore.History(entry.Key.SubcategoryId),
            _progressStore.BlockTarget(entry.Key.SubcategoryId), Today, _progressStore.Targets(entry.Key.SubcategoryId));
        ProgressHint = FormatHint(summary, _progressStore.BlockTarget(entry.Key.SubcategoryId));
    }

    internal static string FormatHint(ProgressSummary s, int? targetBpm)
    {
        var parts = new List<string>();
        // The two most recently logged exercises that have a tempo: "3nps scale · 16ths best 132".
        foreach (var e in s.Exercises.Where(e => e.BestBpm is not null).OrderByDescending(e => e.LastDate).ThenByDescending(e => e.Slot).Take(2))
            parts.Add($"{e.Label} best {e.BestBpm}{(e.TargetBpm is int t && e.TargetFraction is double f ? $" ({f:P0} of {t})" : "")}");
        if (parts.Count == 0 && targetBpm is int target) parts.Add($"target {target} BPM");
        if (s.RecentRating is double r) parts.Add($"rating {r:0.0}/5");
        if (s.Streak > 1) parts.Add($"{s.Streak}-day streak");
        if (s.MinutesLast28Days > 0) parts.Add($"{s.MinutesLast28Days} min in 4 weeks");
        return parts.Count > 0 ? string.Join(" · ", parts) : "No history yet: log what you played (and the BPM) after you practise.";
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void SaveLog()
    {
        if (Current is not { } entry) return;
        _savingLog = true;
        try
        {
            _progressStore.Save(entry.Key.Date, entry.Key.SubcategoryId, LogExercises.ToLogs(), LogRating?.Value, LogNotes);
        }
        finally
        {
            _savingLog = false;
        }
        LogStatus = "Saved ✓";
        LogExercises.SetSuggestions(_progressStore.ExerciseNames(entry.Key.SubcategoryId));
        RefreshProgressHint();
    }

    private bool _savingLog;

    /// <summary>
    /// The same block was saved elsewhere (the Progress window). Reload the strip from the database so a later "Save log"
    /// here can't overwrite that edit with stale lines (the cause of a lost exercise line on 2026-10-17, most likely).
    /// </summary>
    private void OnProgressChangedElsewhere(int subcategoryId)
    {
        if (Current?.Key.SubcategoryId != subcategoryId) return;
        if (!_savingLog)
        {
            _logKey = null;      // force a reload of the fields
            LoadProgressLog();
            LogStatus = "Updated from another window (Progress or Ear Trainer)";
        }
        RefreshProgressHint();
    }

    [RelayCommand]
    private void OpenProgress() => _tools.ShowProgress(Current?.Key.SubcategoryId);

    /// <summary>
    /// Opens the metronome for the selected item (see <see cref="PracticeTempo.Plan"/> for the exercise and tempos) and
    /// starts it. When it stops, the tempo reached goes into this item's log strip (not saved: Save log keeps it).
    /// With Settings → Metronome → "Remember the metronome for each exercise" on, the metronome is set the way it was last
    /// used with this item (<see cref="MetronomeMemory"/>) and keeps what you change for it. Warmups show no target line.
    /// </summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void PracticeWithMetronome()
    {
        if (Current is not { } entry) return;
        var id = entry.Key.SubcategoryId;
        var blockTarget = _progressStore.BlockTarget(id);
        var summary = ProgressStats.Summarize(_progressStore.History(id), blockTarget, Today,
            _progressStore.Targets(id));
        var plan = PracticeTempo.Plan(summary, LogExercises.ToLogs(), CurrentExercise?.StartBpm, blockTarget);

        var title = entry.Name;
        if (plan.ExerciseName is { } name) title += $" · {name}";
        if (plan.NoteValue is { } value) title += $" · {ProgressStats.NoteValueName(value)}";
        var key = entry.Key;
        var memory = new MetronomeMemory(_settingsStore);
        var remembers = memory.Enabled;
        _tools.ShowMetronome(new MetronomeLink(title, plan.StartBpm, plan.TargetBpm, (Subdivision?)plan.NoteValue,
            bpm => OnMetronomeReached(key, entry.Name, plan, bpm),
            Recall: remembers ? () => memory.For(id) : null,
            Remember: remembers ? settings => memory.Remember(id, settings) : null,
            ShowTarget: !entry.IsPinned));
    }

    // ---- Recorder takes for the selected item ----

    private readonly Infrastructure.TakeLinkStore _takeLinks;

    /// <summary>"🎙 Record", or "🎙 Record (2)" when the item already has takes on its day.</summary>
    public string RecordButtonText =>
        Current is { } entry && _takeLinks.For(entry.Key.SubcategoryId, entry.Key.Date).Count is > 0 and var n ? $"🎙 Record ({n})" : "🎙 Record";

    /// <summary>Opens the Recorder for the selected item: new takes attach to its block and day (and the log's first exercise).</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RecordForItem()
    {
        if (Current is not { } entry) return;
        var exercise = LogExercises.ToLogs().Select(l => l.Name.Trim()).FirstOrDefault(n => n.Length > 0);
        _tools.ShowRecorder(new RecorderLink(entry.Key.SubcategoryId, entry.Key.Date, entry.Name, exercise));
    }

    /// <summary>A Rhythm block or Theory → Rhythm reading: the strip offers ♪ Rhythm.</summary>
    public bool IsRhythmItem => CurrentExercise is { } e
        && (e.Owner.Id == RhythmTrainerViewModel.RhythmCategoryId || e.Id == RhythmTrainerViewModel.RhythmReadingId);

    /// <summary>Opens the Rhythm Trainer for the selected item: Log score goes to its block and day.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void PracticeRhythm()
    {
        if (Current is not { } entry) return;
        _tools.ShowRhythmTrainer(new RhythmTrainerLink(entry.Key.SubcategoryId, entry.Key.Date, entry.Name));
    }

    /// <summary>Opens the MIDI player for the selected item: its linked file opens; otherwise pick one and press Link.</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void PlayAlong()
    {
        if (Current is not { } entry) return;
        _tools.ShowMidiPlayer(new MidiPlayerLink(entry.Key.SubcategoryId, entry.Name));
    }

    private string OnMetronomeReached(Infrastructure.PracticeKey key, string itemName, TempoPlan plan, int bpm)
    {
        if (!IsProgressTracked && _logKey == key)
            return $"Reached {bpm} BPM (progress isn't tracked for {itemName})";
        if (_logKey != key)
            return $"Reached {bpm} BPM: not added (select {itemName} on {key.Date:ddd} in the week to log it)";

        var (lines, _) = PracticeTempo.RecordReached(LogExercises.ToLogs(), plan.ExerciseName, plan.NoteValue, bpm);
        LogExercises.Load(lines);
        IsLogExpanded = true;
        LogStatus = $"Metronome: {bpm} BPM added; Save log to keep it";
        return $"Reached {bpm} BPM → in the log for {key.Date:ddd} (Save log there to keep it)";
    }
}
