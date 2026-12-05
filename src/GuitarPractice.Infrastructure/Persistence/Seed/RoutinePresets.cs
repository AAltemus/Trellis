using GuitarPractice.Domain;

namespace GuitarPractice.Infrastructure;

/// <summary>A starter routine: built-in items with weights, and the minutes per day it suits (first run only).</summary>
public sealed record RoutinePreset(
    ExerciseLevel Level,
    string Name,
    string Summary,
    int MinutesPerDay,
    IReadOnlyList<(int SubcategoryId, int Weight)> Items);

/// <summary>
/// The three starter routines (first-run choice and "Start from a preset…"). Built-in IDs only; pinned items (the
/// warmup) carry weight 1 like everywhere else. A test checks every ID is a built-in at or below the preset's level.
/// </summary>
public static class RoutinePresets
{
    public static IReadOnlyList<RoutinePreset> All { get; } =
    [
        new(ExerciseLevel.Beginner, "Beginner",
            "First chords, strumming, tab and your first scale, with a short warmup.", 30,
        [
            (101, 1),                 // Chromatic 1-2-3-4 (warmup)
            (710, 7),                 // Open chords
            (707, 6),                 // Chord changes
            (711, 6),                 // Basic strumming
            (712, 4),                 // Power chords
            (810, 4),                 // Minor pentatonic (first shape)
            (201, 3),                 // Single-string 16ths & tremolo
            (801, 3),                 // Fretboard note names
            (809, 3),                 // Reading tab
        ]),
        new(ExerciseLevel.Intermediate, "Intermediate",
            "Scales and picking, legato, bends and vibrato, rhythm, theory and soloing.", 45,
        [
            (102, 1),                 // Finger permutations (warmup)
            (205, 5),                 // 3nps scale runs
            (204, 4),                 // Pentatonic runs
            (501, 4),                 // 3nps hammer/pull runs
            (601, 4),                 // Pitch-accurate bends
            (604, 3),                 // Vibrato width & speed
            (703, 3),                 // Strumming patterns
            (702, 4),                 // Palm-muted 16ths & gallops
            (804, 4),                 // CAGED system
            (805, 3),                 // Diatonic harmony
            (901, 3),                 // Interval recognition
            (1001, 5),                // Backing-track soloing
            (1002, 4),                // Target chord tones
            (1101, 3),                // Riff writing
        ]),
        new(ExerciseLevel.Advanced, "Advanced",
            "Speed and odd groupings, sweeps and tapping, odd meters, transcription and composing.", 60,
        [
            (102, 1),                 // Finger permutations (warmup)
            (206, 5),                 // Odd groupings
            (208, 4),                 // Speed bursts
            (301, 4),                 // 3nps economy scales
            (403, 4),                 // 5-string arpeggios
            (404, 3),                 // 6-string arpeggios
            (504, 4),                 // Legato scale sequences
            (507, 3),                 // Two-hand tapping
            (605, 3),                 // Vibrato on bent notes
            (706, 4),                 // Odd meters
            (806, 3),                 // Chord construction & extensions
            (907, 4),                 // Transcription
            (1006, 4),                // Modal improvisation
            (1105, 3),                // Solo composition
        ]),
    ];

    public static RoutinePreset For(ExerciseLevel level) => All.Single(p => p.Level == level);
}
