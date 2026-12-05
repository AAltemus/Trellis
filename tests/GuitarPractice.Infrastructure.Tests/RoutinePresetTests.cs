using GuitarPractice.Domain;
using Microsoft.EntityFrameworkCore;

namespace GuitarPractice.Infrastructure.Tests;

public sealed class RoutinePresetTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private List<Subcategory> BuiltIns() =>
        _db.Query(db => db.Subcategories.AsNoTracking().Include(s => s.Category).Where(s => s.IsBuiltIn).ToList());

    private Dictionary<int, int> Weights(int routineId) =>
        _db.Query(db => db.RoutineItems.AsNoTracking().Where(i => i.RoutineId == routineId).ToDictionary(i => i.SubcategoryId, i => i.Weight));

    [Fact]
    public void Every_built_in_exercise_has_a_level_and_none_points_at_a_missing_one()
    {
        var ids = BuiltIns().Select(s => s.Id).ToList();

        Assert.All(ids, id => Assert.NotNull(ExerciseLevels.For(id)));
        Assert.Empty(ExerciseLevels.All.Keys.Except(ids));
        Assert.Null(ExerciseLevels.For(10_001));
        // Every level has items.
        foreach (var level in Enum.GetValues<ExerciseLevel>())
            Assert.Contains(ExerciseLevels.All.Values, l => l == level);
    }

    [Fact]
    public void Presets_use_built_in_exercises_at_or_below_their_level_with_one_pinned_warmup()
    {
        var builtIns = BuiltIns().ToDictionary(s => s.Id);

        Assert.Equal(Enum.GetValues<ExerciseLevel>(), RoutinePresets.All.Select(p => p.Level));
        foreach (var preset in RoutinePresets.All)
        {
            Assert.Equal(preset.Items.Count, preset.Items.Select(i => i.SubcategoryId).Distinct().Count());
            Assert.All(preset.Items, i =>
            {
                Assert.True(builtIns.TryGetValue(i.SubcategoryId, out var s), $"{preset.Name}: {i.SubcategoryId} is not a built-in");
                Assert.Equal(CategoryKind.Exercise, s!.Category.Kind);
                Assert.True(ExerciseLevels.For(s.Id) <= preset.Level, $"{preset.Name}: {s.Name} is {ExerciseLevels.For(s.Id)}");
                Assert.InRange(i.Weight, 1, 10);
                if (s.Pin != PinMode.None) Assert.Equal(1, i.Weight);
            });
            Assert.Single(preset.Items, i => builtIns[i.SubcategoryId].Pin != PinMode.None);
            Assert.InRange(preset.MinutesPerDay, 15, 120);
        }
        // The beginner routine is all beginner items.
        Assert.All(RoutinePresets.For(ExerciseLevel.Beginner).Items, i => Assert.Equal(ExerciseLevel.Beginner, ExerciseLevels.For(i.SubcategoryId)));
    }

    [Fact]
    public void ApplyPreset_replaces_built_in_exercises_and_keeps_own_items_songs_and_minutes()
    {
        var routine = _db.Library.GetOrCreateDefaultRoutine();
        var own = _db.Library.AddSubcategory(2, "My drill");
        var song = _db.Library.AddSubcategory(12, "A song", new SongDetails("Someone", 1));
        _db.Library.SetWeight(routine.Id, own.Id, 7);
        _db.Library.SetWeight(routine.Id, song.Id, 4);
        _db.Library.SetWeight(routine.Id, 101, 1); // in the default and in the beginner preset: updated in place
        _db.Library.SaveSettings(routine.Id, 50, pinnedTimeOnTop: false);
        var preset = RoutinePresets.For(ExerciseLevel.Beginner);

        var returned = _db.Library.ApplyPreset(routine.Id, preset, setMinutes: false);

        var weights = Weights(routine.Id);
        var expected = preset.Items.ToDictionary(i => i.SubcategoryId, i => i.Weight);
        Assert.Equal(expected, returned);
        Assert.Equal(expected.Count + 2, weights.Count);
        Assert.All(expected, kv => Assert.Equal(kv.Value, weights[kv.Key]));
        Assert.Equal(7, weights[own.Id]);
        Assert.Equal(4, weights[song.Id]);
        Assert.All(_db.Query(db => db.RoutineDayBudgets.AsNoTracking().Where(b => b.RoutineId == routine.Id).ToList()),
            b => Assert.Equal(50, b.Minutes));
    }

    [Fact]
    public void ApplyPreset_on_first_run_sets_the_minutes_and_skips_removed_items()
    {
        var routine = _db.Library.GetOrCreateDefaultRoutine();
        _db.Library.Archive(710); // the user removed "Open chords" from the library
        var preset = RoutinePresets.For(ExerciseLevel.Beginner);

        var returned = _db.Library.ApplyPreset(routine.Id, preset, setMinutes: true);

        Assert.DoesNotContain(710, returned.Keys);
        Assert.DoesNotContain(710, Weights(routine.Id).Keys);
        Assert.Equal(preset.Items.Count - 1, Weights(routine.Id).Count);
        var budgets = _db.Query(db => db.RoutineDayBudgets.AsNoTracking().Where(b => b.RoutineId == routine.Id).ToList());
        Assert.Equal(7, budgets.Count);
        Assert.All(budgets, b => Assert.Equal(preset.MinutesPerDay, b.Minutes));
    }

    [Fact]
    public void ApplyPreset_twice_switches_cleanly_between_presets()
    {
        var routine = _db.Library.GetOrCreateDefaultRoutine();
        _db.Library.ApplyPreset(routine.Id, RoutinePresets.For(ExerciseLevel.Advanced), setMinutes: false);
        _db.Library.ApplyPreset(routine.Id, RoutinePresets.For(ExerciseLevel.Intermediate), setMinutes: false);

        Assert.Equal(RoutinePresets.For(ExerciseLevel.Intermediate).Items.ToDictionary(i => i.SubcategoryId, i => i.Weight), Weights(routine.Id));
    }

    [Fact]
    public void HasRoutine_is_false_until_the_default_routine_exists()
    {
        Assert.False(_db.Library.HasRoutine());
        _db.Library.GetOrCreateDefaultRoutine();
        Assert.True(_db.Library.HasRoutine());
    }
}
