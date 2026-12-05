using Microsoft.EntityFrameworkCore;

namespace GuitarPractice.Infrastructure.Tests;

public sealed class ExerciseDescriptionsTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public void Every_built_in_exercise_has_a_description_and_none_points_at_a_missing_one()
    {
        var builtIns = _db.Query(db => db.Subcategories.AsNoTracking().Where(s => s.IsBuiltIn).Select(s => s.Id).ToList());

        Assert.Equal(78, builtIns.Count);
        Assert.All(builtIns, id => Assert.False(string.IsNullOrWhiteSpace(ExerciseDescriptions.For(id)), $"no description for {id}"));
        Assert.Empty(ExerciseDescriptions.All.Keys.Except(builtIns));
        Assert.All(ExerciseDescriptions.All.Values, d => Assert.InRange(d.Length, 60, 330));
    }

    [Fact]
    public void Items_the_user_adds_have_no_description()
    {
        Assert.Null(ExerciseDescriptions.For(10_001));
        Assert.Null(ExerciseDescriptions.For(0));
    }
}
