using FitGy.Models;
using NUnit.Framework;

namespace FitGy.Tests;

public class WorkoutResultTests
{
    [Test]
    [Category("Defense")]
    public void TotalsUseCompletedSetsOnly()
    {
        var result = new WorkoutResult();
        result.UpdateTotals([
            new WorkoutSet { IsCompleted = true, Repetitions = 8, Weight = 30m, DurationSeconds = 20 },
            new WorkoutSet { IsCompleted = false, Repetitions = 99, Weight = 99m, DurationSeconds = 99 },
            new WorkoutSet { IsCompleted = true, Repetitions = 7, Weight = 35m }
        ]);

        Assert.That((result.Sets, result.Repetitions, result.Weight, result.DurationSeconds), Is.EqualTo((2, 15, 35m, 20)));
    }

    [Test]
    [Category("Defense")]
    public void EmptyTotalsPreserveTheExistingNumericResponse()
    {
        var result = new WorkoutResult { Sets = 3, Weight = 20m };
        result.UpdateTotals([]);
        Assert.That((result.Sets, result.Repetitions, result.Weight, result.DurationSeconds), Is.EqualTo((0, 0, 0m, 0)));
    }
}
