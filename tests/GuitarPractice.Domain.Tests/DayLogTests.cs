using GuitarPractice.Domain.Practice;

namespace GuitarPractice.Domain.Tests;

public class DayLogTests
{
    private static ExerciseLog Ex(string name, int? bpm, int? removedRun = null) => new(name, bpm, NoteValue.Sixteenths, removedRun);

    private static DayLog Log(string notes, int? rating, params ExerciseLog[] lines) => DayLog.Of(lines, rating, notes);

    private static void AssertSame(DayLog expected, DayLog actual) =>
        Assert.True(expected.Same(actual), $"expected {Text(expected)}, got {Text(actual)}");

    private static string Text(DayLog log) => $"'{log.Notes}' {log.Rating} [{string.Join("; ", log.Lines)}]";

    [Fact]
    public void Blank_lines_and_spaces_around_text_dont_count()
    {
        AssertSame(DayLog.Empty, DayLog.Of([new ExerciseLog("  ", null, NoteValue.Eighths)], null, "  "));
        AssertSame(DayLog.Empty, DayLog.Of(null, null, null));
        AssertSame(Log("clean", 4, Ex("scale", 120)), DayLog.Of([Ex(" scale ", 120)], 4, " clean "));
    }

    [Fact]
    public void With_nothing_typed_the_stored_log_shows()
    {
        var loaded = Log("old", 3, Ex("scale", 100));
        var saved = Log("new", null, Ex("legato", 90));
        AssertSame(saved, DayLog.Merge(loaded, loaded, saved));
    }

    [Fact]
    public void What_was_typed_stays_when_nothing_else_changed()
    {
        var loaded = Log("old", 3, Ex("scale", 100), Ex("legato", 90));
        var typed = Log("old, then more", 4, Ex("scale", 110));
        AssertSame(typed, DayLog.Merge(loaded, typed, loaded));
    }

    [Fact]
    public void A_trainers_line_and_note_are_added_to_what_was_typed()
    {
        var loaded = Log("first", 3, Ex("m3", 80));
        var typed = Log("first, still typing", 3, Ex("m3", 85));
        var saved = Log("first" + Environment.NewLine + "Ear Trainer 9/10", 3, Ex("m3", 80), Ex("P5", 95));

        AssertSame(Log("first, still typing" + Environment.NewLine + "Ear Trainer 9/10", 3, Ex("m3", 85), Ex("P5", 95)),
            DayLog.Merge(loaded, typed, saved));
    }

    [Fact]
    public void A_line_renamed_or_removed_elsewhere_doesnt_come_back()
    {
        var loaded = Log("", null, Ex("scale", 100), Ex("legato", 90));
        var typed = Log("my note", null, Ex("scale", 100), Ex("legato", 90));

        AssertSame(Log("my note", null, Ex("legato", 90), Ex("3nps scale", 100)),
            DayLog.Merge(loaded, typed, Log("", null, Ex("3nps scale", 100), Ex("legato", 90))));
        AssertSame(Log("my note", null, Ex("legato", 90), Ex("scale", 100, removedRun: 1)),
            DayLog.Merge(loaded, typed, Log("", null, Ex("scale", 100, removedRun: 1), Ex("legato", 90))));
    }

    [Fact]
    public void A_line_deleted_here_stays_deleted_and_equal_lines_arent_doubled()
    {
        var loaded = Log("", null, Ex("scale", 100), Ex("legato", 90));
        AssertSame(Log("", null, Ex("legato", 90), Ex("bends", 60)),
            DayLog.Merge(loaded, Log("", null, Ex("legato", 90)), Log("", null, Ex("scale", 100), Ex("legato", 90), Ex("bends", 60))));
        AssertSame(Log("", null, Ex("scale", 100), Ex("legato", 90), Ex("bends", 60)),
            DayLog.Merge(loaded, Log("", null, Ex("scale", 100), Ex("legato", 90), Ex("bends", 60)), Log("", null, Ex("scale", 100), Ex("legato", 90), Ex("bends", 60))));
    }

    [Fact]
    public void Merging_again_with_the_same_stored_log_changes_nothing()
    {
        var loaded = Log("first", 3, Ex("m3", 80));
        var typed = Log("typed", 5, Ex("m3", 85));
        var saved = Log("first" + Environment.NewLine + "score", 2, Ex("m3", 80), Ex("P5", 95));
        var merged = DayLog.Merge(loaded, typed, saved);
        AssertSame(merged, DayLog.Merge(saved, merged, saved));
        Assert.Equal(5, merged.Rating);
    }
}
