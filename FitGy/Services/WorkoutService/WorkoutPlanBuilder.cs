using FitGy.Models;
using static FitGy.Services.ExerciseSelectionService;
using static FitGy.Services.WorkoutGenerationService;

namespace FitGy.Services;

internal static class WorkoutPlanBuilder
{
    public static PreviewResponse Build(TrainingSettings settings, DateOnly startDate, int weeks,
        IReadOnlyList<DateOnly> dates, IReadOnlyList<Candidate> pool)
    {
        if (pool.Count == 0)
            throw new GenerationException("В справочнике нет подходящих упражнений для вашего уровня, оборудования и исключений.");

        var selected = pool.OrderBy(exercise => exercise.Difficulty)
            .ThenBy(exercise => exercise.Id)
            .DistinctBy(exercise => exercise.MuscleGroupId)
            .Take(3)
            .ToArray();

        var warnings = new List<string>();
        if (selected.Length < 3)
            warnings.Add("В каталоге меньше трёх подходящих групп мышц.");

        var sets = Level(settings.FitnessLevel) == 0 || settings.SessionDurationMinutes < 30 ? 2 : 3;
        var (repetitions, restSeconds) = settings.Goal switch
        {
            "strength" => (6, 120),
            "endurance" => (15, 60),
            _ => (10, 90)
        };
        var exercises = selected.Select((exercise, index) =>
            new PlannedExercise(exercise.Id, exercise.Name, index + 1, sets, repetitions, restSeconds)).ToArray();

        var trainingDates = dates.ToHashSet();
        var totalDays = weeks * WorkoutSchedulingService.DaysPerWeek;
        var days = new List<PlannedDay>(totalDays);
        var sequence = 0;
        for (var offset = 0; offset < totalDays; offset++)
        {
            var date = startDate.AddDays(offset);
            if (trainingDates.Contains(date))
            {
                sequence++;
                days.Add(new(date, "Training", sequence, settings.SessionDurationMinutes, exercises, $"Тренировка №{sequence}"));
            }
            else
            {
                days.Add(new(date, "Rest", null, null, [], "День отдыха"));
            }
        }

        return new(startDate, startDate.AddDays(totalDays - 1), settings.Goal, sequence, totalDays - sequence, days, warnings);
    }
}
