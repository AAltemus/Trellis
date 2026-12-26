namespace GuitarPractice.Domain.Practice;

/// <summary>What a day's log form holds: exercise lines, rating and notes (blank lines and spaces around text don't count).</summary>
public sealed record DayLog(IReadOnlyList<ExerciseLog> Lines, int? Rating, string Notes)
{
    public static DayLog Empty { get; } = new([], null, "");

    public static DayLog Of(IEnumerable<ExerciseLog>? lines, int? rating, string? notes) =>
        new([.. (lines ?? []).Select(l => l with { Name = l.Name.Trim() }).Where(l => l.Name.Length > 0 || l.Bpm is not null)], rating, (notes ?? "").Trim());

    public bool Same(DayLog other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Rating == other.Rating && Notes == other.Notes && Lines.SequenceEqual(other.Lines);
    }

    /// <summary>
    /// The form was loaded as <paramref name="loaded"/>, then edited to <paramref name="typed"/>, while
    /// <paramref name="saved"/> was stored by something else (a trainer's score, another window). Keeps both: what was
    /// typed, plus what the other one added. Lines left alone here follow the other one (renamed or removed there).
    /// </summary>
    public static DayLog Merge(DayLog loaded, DayLog typed, DayLog saved)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(typed);
        ArgumentNullException.ThrowIfNull(saved);
        if (typed.Same(loaded)) return saved;

        List<ExerciseLog> lines = [], before = [.. loaded.Lines], added = [.. saved.Lines];
        foreach (var line in typed.Lines)
        {
            var untouched = before.Remove(line);
            if (added.Remove(line) || !untouched) lines.Add(line);
        }
        foreach (var line in before) added.Remove(line); // edited or deleted here: the stored version goes
        lines.AddRange(added);

        var notes = typed.Notes == loaded.Notes ? saved.Notes
            : saved.Notes == loaded.Notes || typed.Notes.Contains(saved.Notes, StringComparison.Ordinal) ? typed.Notes
            : typed.Notes + Environment.NewLine + (saved.Notes.StartsWith(loaded.Notes, StringComparison.Ordinal) ? saved.Notes[loaded.Notes.Length..].Trim() : saved.Notes);
        return new DayLog(lines, typed.Rating == loaded.Rating ? saved.Rating : typed.Rating, notes.Trim());
    }
}
