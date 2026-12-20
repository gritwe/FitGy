using FitGy.Models;
using FitGy.Services;
using NUnit.Framework;

namespace FitGy.Tests;

public class WorkoutRulesTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 16);

    [Test]
    [Category("Defense")]
    public void ScheduleUsesIsoWeekdaysAcrossTwoWeeksStartingMidweek()
    {
        var dates = new WorkoutSchedulingService().Schedule(Wednesday, [1, 7], 2);

        Assert.That(dates, Is.EqualTo(new[]
        {
            Wednesday.AddDays(4), Wednesday.AddDays(5),
            Wednesday.AddDays(11), Wednesday.AddDays(12)
        }));
    }

    [TestCase(0, 3)]
    [TestCase(3, 3)]
    [TestCase(3, 8)]
    public void ScheduleRejectsOutOfRangeOrDuplicateWeekdays(int first, int second)
    {
        Assert.Throws<ArgumentException>(() => new WorkoutSchedulingService().Schedule(Wednesday, [first, second], 1));
    }

    [TestCase(0)]
    [TestCase(9)]
    public void ScheduleRejectsUnsupportedWeeks(int weeks)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorkoutSchedulingService().Schedule(Wednesday, [3], weeks));
    }

    [Test]
    public void ScheduleRejectsPeriodBeyondMaximumDate()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WorkoutSchedulingService().Schedule(DateOnly.MaxValue.AddDays(-5), [3], 1));
    }

    [TestCase(true, false, false, true)]
    [TestCase(false, false, false, false)]
    [TestCase(true, true, false, false)]
    [TestCase(false, true, true, true)]
    public void EquipmentChecksBothBodyweightAndRequiredLinks(
        bool bodyweight, bool hasRequiredLink, bool ownsEquipment, bool expected)
    {
        int[] required = hasRequiredLink ? [5] : [];
        var available = ownsEquipment ? new HashSet<int> { 5 } : new HashSet<int>();

        Assert.That(ExerciseSelectionService.HasEquipment(bodyweight, required, available), Is.EqualTo(expected));
    }

    [Test]
    [Category("Defense")]
    public void CalendarKeepsSkippedWorkoutAndFillsUnscheduledDatesWithRest()
    {
        var days = new WorkoutCalendarService().FromSavedProgram(Wednesday, Wednesday.AddDays(6),
        [
            new Workout { Id = 13, Date = Wednesday, Status = "Skipped", SequenceNumber = 1, DurationMinutes = 45 },
            new Workout { Id = 14, Date = Wednesday.AddDays(1), Status = "Planned", SequenceNumber = 2, DurationMinutes = 45 }
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(days.Days.Select(day => day.DayNumber), Is.EqualTo(Enumerable.Range(1, 7)));
            Assert.That(days.TrainingDaysCount, Is.EqualTo(2));
            Assert.That(days.RestDaysCount, Is.EqualTo(5));
            Assert.That(days.Days[0].WorkoutStatus, Is.EqualTo("Skipped"));
            Assert.That(days.Days[0].Type, Is.EqualTo("Training"));
            Assert.That(days.Days[2].Type, Is.EqualTo("Rest"));
            Assert.That(days.Days[2].WorkoutId, Is.Null);
            Assert.That(days.Warnings, Has.Count.EqualTo(1));
        });
    }

    [Test]
    [Category("Defense")]
    public void CalendarRejectsTwoWorkoutsOnOneDate()
    {
        var service = new WorkoutCalendarService();

        Assert.Throws<ArgumentException>(() => service.FromSavedProgram(Wednesday, Wednesday.AddDays(6),
            [new Workout { Date = Wednesday }, new Workout { Date = Wednesday }]));
    }
}

