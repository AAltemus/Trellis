using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GuitarPractice.Audio;
using GuitarPractice.Infrastructure;

namespace GuitarPractice.App.ViewModels;

public sealed record SubdivisionOption(Subdivision Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>An entry in the metronome's output picker; <see cref="Device"/> null = the system default output.</summary>
public sealed record OutputDeviceOption(AudioDeviceInfo? Device, string Label)
{
    public override string ToString() => Label;
}

/// <summary>The metronome's output device (AppSettings "metronomeOutput"), by name + driver; null name = system default.</summary>
public sealed record MetronomeOutputSettings(string? DeviceName = null, int Driver = -1);

/// <summary>
/// "Practice with metronome": the practice item the metronome is playing for. <see cref="Reached"/> gets the tempo heard
/// last when playback stops and returns a line for the metronome window ("152 BPM → in the log").
/// With Settings → Metronome → "Remember the metronome for each exercise" on, <see cref="Recall"/> gives the settings last
/// used with the item (null = none yet: the start tempo, note value and target apply as without it) and
/// <see cref="Remember"/> keeps them; both null when it's off.
/// <see cref="ShowTarget"/> false (warmups): no "Target … BPM" line; the trainer's target is still set.
/// </summary>
public sealed record MetronomeLink(string Title, int? StartBpm, int? TargetBpm, Subdivision? Subdivision, Func<int, string> Reached,
    Func<MetronomeSettings?>? Recall = null, Action<MetronomeSettings>? Remember = null, bool ShowTarget = true);

/// <summary>
/// Tools → Metronome. All timing (including gap training and the tempo trainer) lives in <see cref="MetronomeEngine"/>
/// on the audio thread; this view model publishes settings, remembers them between sessions, and turns the engine's
/// tick reports into beat lights, offset by the output latency so a light flashes when its click is heard.
/// </summary>
public sealed partial class MetronomeViewModel : ObservableObject, IDisposable
{
    public const string SettingsKey = "metronome";

    private static readonly TimeSpan FlashLength = TimeSpan.FromMilliseconds(110);
    private static readonly TimeSpan TapReset = TimeSpan.FromSeconds(2);

    private readonly IAudioOutput _output;
    private readonly SettingsStore _settingsStore;
    private readonly DispatcherTimer _uiTimer;
    private readonly Queue<MetronomeTick> _pendingTicks = new();
    private readonly List<long> _taps = [];
    private readonly bool _loading;
    private MetronomeEngine? _engine;
    private long _flashOffAt;

    public MetronomeViewModel(IAudioDevices devices, SettingsStore settingsStore)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(settingsStore);
        _output = devices.CreateOutput(); // owned: disposed with the window
        _settingsStore = settingsStore;
        _uiTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(10), DispatcherPriority.Render, (_, _) => PumpTicks());
        _uiTimer.Stop(); // that constructor starts the timer; it only runs while playing

        _loading = true;
        Apply((settingsStore.Get<MetronomeSettings>(SettingsKey) ?? new MetronomeSettings()).Normalized());
        RefreshPatterns(MatchingPatternName());
        LoadOutputs();
        _loading = false;
        RebuildBeatLights();
        RebuildDrumGrid();
    }

    // ---- Options ----

    public IReadOnlyList<int> BeatsPerBarOptions { get; } = Enumerable.Range(1, 12).ToList();

    public IReadOnlyList<SubdivisionOption> SubdivisionOptions { get; } =
    [
        new(Subdivision.Quarters, "♩ Quarter notes"),
        new(Subdivision.Eighths, "♪♪ Eighth notes"),
        new(Subdivision.Triplets, "3 Triplets"),
        new(Subdivision.Sixteenths, "♬♬ Sixteenth notes"),
        new(Subdivision.Quintuplets, "5 Quintuplets"),
        new(Subdivision.Sextuplets, "6 Sextuplets"),
        new(Subdivision.Septuplets, "7 Septuplets"),
        new(Subdivision.ThirtySeconds, "8 Thirty-second notes"),
    ];

    public IReadOnlyList<int> GapBarOptions { get; } = Enumerable.Range(1, 8).ToList();

    public IReadOnlyList<double> TrainerStepOptions { get; } = [1, 2, 3, 4, 5, 10];

    public IReadOnlyList<int> TrainerEveryOptions { get; } = [1, 2, 4, 8, 16];

    public ObservableCollection<BeatLightViewModel> BeatLights { get; } = [];

    // ---- Settings ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BpmText), nameof(BpmCaption))]
    private double _bpm = 120;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBackbeat), nameof(IsBackbeatOn))]
    private int _beatsPerBar = 4;

    /// <summary>Click only on 2 and 4 (beep click, even beats per bar; see <see cref="MetronomeSettings.IsBackbeat"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBackbeatOn))]
    private bool _backbeat;

    public bool CanBackbeat => BeatsPerBar >= 2 && BeatsPerBar % 2 == 0;

    /// <summary>The backbeat is what's playing: beats 2 and 4 light as accents, and "Accent beat 1" doesn't apply.</summary>
    public bool IsBackbeatOn => Backbeat && CanBackbeat && !IsDrums;

    [ObservableProperty]
    private SubdivisionOption? _selectedSubdivision;

    [ObservableProperty]
    private bool _accentFirstBeat = true;

    [ObservableProperty]
    private double _volume = 100; // percent, 0–200

    [ObservableProperty]
    private bool _gapEnabled;

    [ObservableProperty]
    private int _gapPlayBars = 3;

    [ObservableProperty]
    private int _gapMuteBars = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BpmText), nameof(BpmCaption))]
    private bool _trainerEnabled;

    [ObservableProperty]
    private double _trainerStepBpm = 2;

    [ObservableProperty]
    private int _trainerEveryBars = 4;

    [ObservableProperty]
    private decimal? _trainerTargetBpm = 160;

    // ---- Live state ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartStopText), nameof(LiveText), nameof(BpmText), nameof(BpmCaption))]
    private bool _isPlaying;

    /// <summary>The tempo being heard (the tempo trainer's current step); 0 until the first beat is heard.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BpmText), nameof(BpmCaption))]
    private double _currentBpm;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LiveText))]
    private bool _isMutedBar;

    [ObservableProperty]
    private string _status = "Space: start/stop · ↑/↓: ±1 BPM · PgUp/PgDn: ±5 · T: tap";

    [ObservableProperty]
    private string? _error;

    /// <summary>While the tempo trainer plays, the big number follows its steps; <see cref="Bpm"/> stays the start tempo.</summary>
    private bool ShowsTrainerTempo => IsPlaying && TrainerEnabled && CurrentBpm > 0;

    public string BpmText => (ShowsTrainerTempo ? CurrentBpm : Math.Round(Bpm)).ToString("0.#", CultureInfo.InvariantCulture);

    public string BpmCaption => ShowsTrainerTempo ? $"BPM · started at {Math.Round(Bpm):0}" : "BPM";

    public string StartStopText => IsPlaying ? "■ Stop" : "▶ Start";

    /// <summary>"Silent bar" while gap training mutes a bar.</summary>
    public string LiveText => IsPlaying && IsMutedBar ? "silent bar: keep time!" : "";

    private MetronomeSettings Settings => new MetronomeSettings(
        Math.Round(Bpm),
        BeatsPerBar,
        SelectedSubdivision?.Value ?? Subdivision.Quarters,
        AccentFirstBeat,
        (float)(Volume / 100.0),
        GapEnabled,
        GapPlayBars,
        GapMuteBars,
        TrainerEnabled,
        TrainerStepBpm,
        TrainerEveryBars,
        (double)(TrainerTargetBpm ?? 160),
        SelectedSound?.Value ?? MetronomeSound.Click,
        _pattern,
        Backbeat).Normalized();

    private void Apply(MetronomeSettings s)
    {
        Bpm = s.Bpm;
        BeatsPerBar = s.BeatsPerBar;
        SelectedSubdivision = SubdivisionOptions.FirstOrDefault(o => o.Value == s.Subdivision) ?? SubdivisionOptions[0];
        AccentFirstBeat = s.AccentFirstBeat;
        Backbeat = s.Backbeat;
        Volume = Math.Round(s.Volume * 100);
        GapEnabled = s.GapEnabled;
        GapPlayBars = s.GapPlayBars;
        GapMuteBars = s.GapMuteBars;
        TrainerEnabled = s.TrainerEnabled;
        TrainerStepBpm = s.TrainerStepBpm;
        TrainerEveryBars = s.TrainerEveryBars;
        TrainerTargetBpm = (decimal)s.TrainerTargetBpm;
        SelectedSound = SoundOptions.FirstOrDefault(o => o.Value == s.Sound) ?? SoundOptions[0];
        var pattern = s.Drums ?? DrumPattern.BasicRock;
        _pattern = pattern.BeatsPerBar == s.BeatsPerBar && pattern.Subdivision == s.Subdivision
            ? pattern
            : pattern.Resize(s.BeatsPerBar, s.Subdivision);
        PatternName = _pattern.Name;
    }

    partial void OnBpmChanged(double value)
    {
        var clamped = Math.Clamp(Math.Round(value), MetronomeSettings.MinBpm, 300);
        if (clamped != value)
        {
            Bpm = clamped; // re-enters with the rounded value
            return;
        }
        if (IsPlaying) CurrentBpm = value; // a new tempo restarts the trainer there; don't wait a beat to show it
        Publish();
    }

    partial void OnBeatsPerBarChanged(int value)
    {
        RebuildBeatLights();
        FitPatternToMeter();
        Publish();
    }

    partial void OnAccentFirstBeatChanged(bool value)
    {
        RebuildBeatLights();
        Publish();
    }

    partial void OnBackbeatChanged(bool value)
    {
        RebuildBeatLights();
        Publish();
    }

    partial void OnSelectedSubdivisionChanged(SubdivisionOption? value)
    {
        FitPatternToMeter();
        Publish();
    }
    partial void OnVolumeChanged(double value) => Publish();
    partial void OnGapEnabledChanged(bool value) => Publish();
    partial void OnGapPlayBarsChanged(int value) => Publish();
    partial void OnGapMuteBarsChanged(int value) => Publish();
    partial void OnTrainerEnabledChanged(bool value) => Publish();
    partial void OnTrainerStepBpmChanged(double value) => Publish();
    partial void OnTrainerEveryBarsChanged(int value) => Publish();
    partial void OnTrainerTargetBpmChanged(decimal? value) => Publish();

    private void Publish()
    {
        if (_loading) return;
        if (_engine is not null) _engine.Settings = Settings;
    }

    // ---- Link to a practice item ----

    private MetronomeLink? _link;

    /// <summary>"Playing for: Alternate picking · Trills · 16ths", or null when not linked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLinked))]
    private string? _linkTitle;

    /// <summary>What happened to the last tempo reached ("152 BPM → in the log").</summary>
    [ObservableProperty]
    private string? _linkStatus;

    public bool IsLinked => LinkTitle is not null;

    /// <summary>Shown when a link put back the settings last used with its item.</summary>
    public const string RestoredNote = "Set the way you last used it with this exercise.";

    /// <summary>
    /// Plays for a practice item: its start tempo, note value and target (as the trainer's target; whether the trainer
    /// ramps stays the user's choice), then starts. With settings remembered for the item (<see cref="MetronomeLink.Recall"/>)
    /// those come back instead, all but the volume. A link that was playing is stopped first, so it gets its tempo and
    /// its settings; one that was stopped keeps the settings it has now.
    /// </summary>
    public void Link(MetronomeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (IsPlaying) StopPlayback();
        else RememberForLink();
        _link = link;
        LinkTitle = link.Title;
        var targetText = link.TargetBpm is int t ? $"Target {t} BPM (the trainer ramps toward it when on)" : null;
        if (Recall(link) is { } saved)
        {
            Restore(saved);
            LinkStatus = link.TargetBpm is not int target || !link.ShowTarget ? RestoredNote
                : TrainerTargetBpm == target ? $"{RestoredNote} {targetText}"
                : $"{RestoredNote} Target {target} BPM; the trainer is set to {TrainerTargetBpm:0} BPM.";
        }
        else
        {
            LinkStatus = link.ShowTarget ? targetText : null;
            if (link.StartBpm is int start) Bpm = start;
            if (link.Subdivision is { } sub) SelectedSubdivision = SubdivisionOptions.First(o => o.Value == sub);
            if (link.TargetBpm is int target) TrainerTargetBpm = target;
        }
        StartPlayback();
    }

    private static MetronomeSettings? Recall(MetronomeLink link)
    {
        if (link.Recall is null) return null;
        try
        {
            return link.Recall();
        }
#pragma warning disable CA1031 // A preference that can't be read must never break the metronome: play as without it.
        catch (Exception ex)
        {
            Trace.TraceWarning($"Reading the metronome settings for {link.Title} failed: {ex.Message}");
            return null;
        }
#pragma warning restore CA1031
    }

    /// <summary>Puts back settings remembered for a practice item; the volume stays as it is (it's about the speakers).</summary>
    private void Restore(MetronomeSettings saved)
    {
        Apply(saved.Normalized() with { Volume = (float)(Volume / 100.0) });
        RefreshPatterns(MatchingPatternName());
        RebuildBeatLights();
        RebuildDrumGrid();
        Publish();
    }

    /// <summary>Keeps the current settings for the linked item (when it remembers them).</summary>
    private void RememberForLink()
    {
        if (_link?.Remember is not { } remember) return;
        try
        {
            remember(Settings);
        }
#pragma warning disable CA1031 // Losing a preference must never break the metronome.
        catch (Exception ex)
        {
            Trace.TraceWarning($"Saving the metronome settings for {_link.Title} failed: {ex.Message}");
        }
#pragma warning restore CA1031
    }

    [RelayCommand]
    private void Unlink()
    {
        RememberForLink();
        _link = null;
        LinkTitle = null;
        LinkStatus = null;
    }

    private void ReportReached()
    {
        if (_link is null || CurrentBpm <= 0) return; // nothing heard yet
        var bpm = (int)Math.Round(CurrentBpm);
        try
        {
            LinkStatus = _link.Reached(bpm);
        }
#pragma warning disable CA1031 // Logging the tempo must never break the metronome.
        catch (Exception ex)
        {
            LinkStatus = $"Reached {bpm} BPM (couldn't add it to the log: {ex.Message})";
        }
#pragma warning restore CA1031
    }

    // ---- Commands ----

    [RelayCommand]
    private void StartStop()
    {
        if (IsPlaying) StopPlayback();
        else StartPlayback();
    }

    /// <summary>"+1", "-5"...</summary>
    [RelayCommand]
    private void AdjustBpm(string? delta)
    {
        if (int.TryParse(delta, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var d)) Bpm += d;
    }

    /// <summary>Tap tempo: average of the last four intervals; a 2 s pause starts over.</summary>
    [RelayCommand]
    private void Tap()
    {
        var now = Stopwatch.GetTimestamp();
        if (_taps.Count > 0 && Stopwatch.GetElapsedTime(_taps[^1], now) > TapReset) _taps.Clear();
        _taps.Add(now);
        if (_taps.Count > 5) _taps.RemoveAt(0);
        if (_taps.Count < 2) return;

        var seconds = Stopwatch.GetElapsedTime(_taps[0], now).TotalSeconds / (_taps.Count - 1);
        if (seconds > 0) Bpm = 60.0 / seconds;
    }

    // ---- Output device ----

    public const string OutputSettingsKey = "metronomeOutput";

    /// <summary>The output chosen here, among <paramref name="devices"/> (other tools play through it too); null for the
    /// system default or when it isn't connected.</summary>
    public static AudioDeviceInfo? SavedOutput(SettingsStore settings, IEnumerable<AudioDeviceInfo> devices)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Get<MetronomeOutputSettings>(OutputSettingsKey) is { DeviceName: { } name } saved
            ? OutputDevices.Find(devices, name, saved.Driver)
            : null;
    }

    public ObservableCollection<OutputDeviceOption> Outputs { get; } = [];

    [ObservableProperty]
    private OutputDeviceOption? _selectedOutput;

    [ObservableProperty]
    private string? _outputNote;

    /// <summary>System default first, then every output under every driver (lowest latency first per device).</summary>
    private void LoadOutputs()
    {
        Outputs.Add(new OutputDeviceOption(null, "System default output"));
        IReadOnlyList<AudioDeviceInfo> devices = [];
        try
        {
            devices = OutputDevices.Sorted(_output.Devices);
        }
#pragma warning disable CA1031 // No audio library or devices: the picker just offers the default.
        catch (Exception ex)
        {
            Trace.TraceWarning($"Listing output devices failed: {ex.Message}");
        }
#pragma warning restore CA1031
        foreach (var d in devices) Outputs.Add(new OutputDeviceOption(d, OutputDevices.Label(d)));

        var saved = _settingsStore.Get<MetronomeOutputSettings>(OutputSettingsKey) ?? new MetronomeOutputSettings();
        var match = OutputDevices.Find(devices, saved.DeviceName, saved.Driver);
        SelectedOutput = Outputs.FirstOrDefault(o => o.Device == match) ?? Outputs[0];
        OutputNote = saved.DeviceName is not null && match is null
            ? $"“{saved.DeviceName}” isn't connected: using the system default."
            : null;
    }

    partial void OnSelectedOutputChanged(OutputDeviceOption? value)
    {
        if (_loading) return;
        OutputNote = null;
        try
        {
            _settingsStore.Set(OutputSettingsKey, new MetronomeOutputSettings(value?.Device?.Name, value?.Device?.Driver ?? -1));
        }
#pragma warning disable CA1031 // Losing a preference must never break the metronome.
        catch (Exception ex)
        {
            Trace.TraceWarning($"Saving the metronome output failed: {ex.Message}");
        }
#pragma warning restore CA1031
        if (IsPlaying)
        {
            StopPlayback();   // reopen on the new device
            StartPlayback();
        }
    }

    // ---- Playback ----

    private void StartPlayback()
    {
        Error = null;
        SaveSettings();
        try
        {
            var deviceId = SelectedOutput?.Device?.Id;
            var rate = _output.GetPreferredSampleRate(deviceId);
            if (_engine?.SampleRate != rate) _engine = new MetronomeEngine(rate);
            _engine.Settings = Settings;
            while (_engine.TryDequeueTick(out _)) { }
            _pendingTicks.Clear();
            _engine.Start();
            _output.Start(new AudioStreamOptions(DeviceId: deviceId, SampleRate: rate, FramesPerBuffer: 256), _engine.Render);
        }
#pragma warning disable CA1031 // Any audio failure (no device, driver error, missing native lib) is shown, not thrown.
        catch (Exception ex)
        {
            _engine?.Stop();
            Error = $"Couldn't start audio: {ex.Message}";
            return;
        }
#pragma warning restore CA1031

        CurrentBpm = 0;
        IsMutedBar = false;
        IsPlaying = true;
        var device = _output.DeviceName;
        Status = $"{device ?? "Default output"} · {_output.SampleRate / 1000.0:0.#} kHz · latency {_output.OutputLatency.TotalMilliseconds:0} ms";
        _uiTimer.Start();
    }

    private void StopPlayback()
    {
        _engine?.Stop();
        _output.Stop();
        _uiTimer.Stop();
        IsPlaying = false;
        ReportReached();
        RememberForLink();
        IsMutedBar = false;
        foreach (var light in BeatLights) light.IsLit = false;
        ClearNowStep();
    }

    /// <summary>UI thread, ~100 Hz: light the beat whose click is being heard now.</summary>
    private void PumpTicks()
    {
        if (_engine is null) return;
        while (_engine.TryDequeueTick(out var tick)) _pendingTicks.Enqueue(tick);

        var now = Stopwatch.GetTimestamp();
        var latency = (long)(_output.OutputLatency.TotalSeconds * Stopwatch.Frequency);
        MetronomeTick? due = null;     // latest beat heard (lights)
        MetronomeTick? dueStep = null; // latest tick of any kind heard (drum grid)
        while (_pendingTicks.TryPeek(out var next) && next.Timestamp + latency <= now)
        {
            dueStep = _pendingTicks.Dequeue();
            if (dueStep.Value.Kind != ClickKind.Subdivision) due = dueStep;
        }
        if (dueStep is { } step && IsDrums)
            ShowNowStep(step.Beat * (SelectedSubdivision is { } sub ? (int)sub.Value : 1) + step.SubTick);

        if (due is { } beat)
        {
            CurrentBpm = beat.Bpm;
            IsMutedBar = beat.Muted;
            for (var i = 0; i < BeatLights.Count; i++)
            {
                BeatLights[i].IsLit = i == beat.Beat;
                BeatLights[i].IsMuted = beat.Muted;
            }
            _flashOffAt = now + (long)(FlashLength.TotalSeconds * Stopwatch.Frequency);
        }
        else if (_flashOffAt != 0 && now >= _flashOffAt)
        {
            foreach (var light in BeatLights) light.IsLit = false;
            _flashOffAt = 0;
        }
    }

    private void RebuildBeatLights()
    {
        BeatLights.Clear();
        for (var i = 0; i < BeatsPerBar; i++)
            BeatLights.Add(new BeatLightViewModel(i + 1, isAccent: IsBackbeatOn ? i % 2 == 1 : i == 0 && AccentFirstBeat));
    }

    private void SaveSettings()
    {
        try
        {
            _settingsStore.Set(SettingsKey, Settings);
        }
#pragma warning disable CA1031 // Losing a preference must never break the metronome.
        catch (Exception ex)
        {
            Trace.TraceWarning($"Saving metronome settings failed: {ex.Message}");
        }
#pragma warning restore CA1031
    }

    private bool _disposed;

    public void Dispose()
    {
        // Disposed by the window on close, then again by the DI container when the app exits (after the database
        // services are gone): only the first call may do anything.
        if (_disposed) return;
        _disposed = true;
        if (IsPlaying) StopPlayback();
        else RememberForLink();
        _uiTimer.Stop();
        SaveSettings();
        _output.Dispose();
    }
}

public sealed partial class BeatLightViewModel(int number, bool isAccent) : ObservableObject
{
    public int Number { get; } = number;
    public bool IsAccent { get; } = isAccent;

    [ObservableProperty]
    private bool _isLit;

    /// <summary>Gap training: this bar is silent; the light still moves (hollow) so you can check your time.</summary>
    [ObservableProperty]
    private bool _isMuted;
}
