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

        var ordered = pool.OrderBy(exercise => exercise.Difficulty).ThenBy(exercise => exercise.Id).ToArray();
        var legs = ordered.FirstOrDefault(exercise => exercise.Movement is Pattern.Squat or Pattern.Hinge or Pattern.Hamstrings);
        var push = ordered.FirstOrDefault(exercise => exercise.Movement is Pattern.HorizontalPush or Pattern.VerticalPush);
        var pull = ordered.FirstOrDefault(exercise => exercise.Movement is Pattern.HorizontalPull or Pattern.VerticalPull);
        var selected = new[] { legs, push, pull }.OfType<Candidate>().ToArray();
        if (selected.Length == 0)
            selected = ordered.Take(3).ToArray();

        var warnings = new List<string>();
        if (legs is null) warnings.Add("Для ног нет подходящего упражнения.");
        if (push is null) warnings.Add("Нет подходящего жимового упражнения.");
        if (pull is null) warnings.Add("Нет подходящего тягового упражнения.");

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
