using FitGy.Models;
using FitGy.Services;
using NUnit.Framework;
using static FitGy.Services.ExerciseSelectionService;

namespace FitGy.Tests;

public class WorkoutPlanBuilderTests
{
    [Test]
    [Category("Defense")]
    public void FullBodyPicksUpToThreeDifferentGroupsInStableOrder()
    {
        var monday = new DateOnly(2026, 12, 14);
        var thursday = monday.AddDays(3);
        var settings = new TrainingSettings
        {
            Goal = "strength",
            FitnessLevel = "beginner",
            SessionDurationMinutes = 45
        };
        Candidate[] pool =
        [
            new(9, "Первое упражнение группы 1", 1, 0),
            new(3, "Второе упражнение группы 1", 1, 0),
            new(4, "Группа 2", 2, 0),
            new(5, "Группа 3", 3, 0),
            new(6, "Группа 4", 4, 0)
        ];

        var preview = WorkoutPlanBuilder.Build(settings, monday, 1, [monday, thursday], pool);

        Assert.That(preview.TrainingDaysCount, Is.EqualTo(2));
        Assert.That(preview.RestDaysCount, Is.EqualTo(5));
        foreach (var day in preview.Days.Where(day => day.Type == "Training"))
        {
            Assert.That(day.Exercises.Select(e => e.ExerciseId), Is.EqualTo(new[] { 3, 4, 5 }));
            Assert.That(day.Exercises.All(e => e.Sets == 2 && e.Repetitions == 6 && e.RestSeconds == 120), Is.True);
        }
    }

    [Test]
    [Category("Defense")]
    public void EmptyPoolCannotProduceAProgram()
    {
        var start = new DateOnly(2026, 12, 14);
        Assert.Throws<GenerationException>(() => WorkoutPlanBuilder.Build(new TrainingSettings(), start, 1, [start], []));
    }
}
