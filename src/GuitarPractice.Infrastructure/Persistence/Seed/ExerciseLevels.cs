using GuitarPractice.Domain;

namespace GuitarPractice.Infrastructure;

/// <summary>
/// How hard each built-in exercise is (Beginner / Intermediate / Advanced), for the library's level tag and filter and
/// for the starter routines. Kept in code like <see cref="ExerciseDescriptions"/>: no migration, can be re-graded in any
/// release, built-in IDs only (category * 100 + n). A test checks that every built-in has one.
/// </summary>
public static class ExerciseLevels
{
    private const ExerciseLevel B = ExerciseLevel.Beginner;
    private const ExerciseLevel I = ExerciseLevel.Intermediate;
    private const ExerciseLevel A = ExerciseLevel.Advanced;

    /// <summary>The level of a built-in subcategory, or null (user-created items, songs).</summary>
    public static ExerciseLevel? For(int subcategoryId) =>
        All.TryGetValue(subcategoryId, out var level) ? level : null;

    internal static readonly IReadOnlyDictionary<int, ExerciseLevel> All = new Dictionary<int, ExerciseLevel>
    {
        // Warmup
        [101] = B, [102] = I, [103] = B, [104] = B, [105] = I, [106] = B,
        // Alternate picking
        [201] = B, [202] = I, [203] = I, [204] = B, [205] = I, [206] = A, [207] = I, [208] = I,
        // Economy picking
        [301] = I, [302] = I, [303] = I, [304] = A, [305] = A,
        // Sweep picking
        [401] = I, [402] = A, [403] = A, [404] = A, [405] = A, [406] = A, [407] = A,
        // Legato
        [501] = I, [502] = B, [503] = I, [504] = A, [505] = B, [506] = I, [507] = A,
        // Bending & vibrato
        [601] = B, [602] = I, [603] = I, [604] = B, [605] = I, [606] = I,
        // Rhythm
        [701] = B, [702] = I, [703] = B, [704] = I, [705] = I, [706] = A, [707] = B, [708] = I, [709] = I,
        [710] = B, [711] = B, [712] = B,
        // Theory
        [801] = B, [802] = I, [803] = I, [804] = I, [805] = I, [806] = A, [807] = I, [808] = B, [809] = B, [810] = B,
        // Ear training
        [901] = B, [902] = B, [903] = I, [904] = B, [905] = I, [906] = I, [907] = A,
        // Improvisation
        [1001] = B, [1002] = I, [1003] = I, [1004] = B, [1005] = B, [1006] = A, [1007] = B, [1008] = I,
        // Composition
        [1101] = B, [1102] = I, [1103] = I, [1104] = I, [1105] = A, [1106] = I, [1107] = I,
    };
}
