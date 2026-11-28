using FitGy.Models;

namespace FitGy.Services;

public sealed class WorkoutCalendarService
{
    private readonly WorkoutSchedulingService _scheduling;

    public WorkoutCalendarService(WorkoutSchedulingService scheduling)
    {
        _scheduling = scheduling;
    }

    public sealed record CalendarDay(
        DateOnly Date,
        int DayNumber,
        int DayOfWeek,
        string Type,
        int? WorkoutId,
        int? SequenceNumber,
        int? DurationMinutes,
        string? WorkoutStatus);

    public sealed record CalendarResponse(
        DateOnly StartDate,
        DateOnly EndDate,
        int TotalDays,
        int TrainingDaysCount,
        int RestDaysCount,
        IReadOnlyList<CalendarDay> Days,
        IReadOnlyList<string> Warnings);

    public CalendarResponse Preview(DateOnly startDate, TrainingSettings settings) =>
        Preview(startDate, settings, WorkoutSchedulingService.DefaultProgramWeeks);

    public CalendarResponse Preview(DateOnly startDate, TrainingSettings settings, int weeks)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.DaysPerWeek is < 1 or > 7 || settings.SessionDurationMinutes is < 15 or > 180
            || settings.TrainingDays is null || settings.TrainingDays.Length != settings.DaysPerWeek)
            throw new ArgumentException("Анкета тренировок содержит некорректное расписание.", nameof(settings));

        var workoutDates = _scheduling.Schedule(startDate, settings.TrainingDays, weeks);
        var trainingSet = workoutDates.ToHashSet();
        var totalDays = weeks * WorkoutSchedulingService.DaysPerWeek;
        var days = new List<CalendarDay>(totalDays);
        var sequence = 0;
        for (var offset = 0; offset < totalDays; offset++)
        {
            var date = startDate.AddDays(offset);
            var training = trainingSet.Contains(date);
            days.Add(new CalendarDay(
                date, offset + 1, WorkoutSchedulingService.IsoDayOfWeek(date),
                training ? "Training" : "Rest",
                null, training ? ++sequence : null,
                training ? settings.SessionDurationMinutes : null, null));
        }
        return Build(days);
    }

    public CalendarResponse FromSavedProgram(DateOnly startDate, IReadOnlyList<Workout> workouts)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        if (!WorkoutSchedulingService.IsValidStartDate(startDate, WorkoutSchedulingService.DefaultProgramWeeks))
            throw new ArgumentOutOfRangeException(nameof(startDate));
        return FromSavedProgram(startDate, startDate.AddDays(WorkoutSchedulingService.ProgramDays - 1), workouts);
    }

    public CalendarResponse FromSavedProgram(DateOnly startDate, DateOnly endDate, IReadOnlyList<Workout> workouts)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        if (!WorkoutSchedulingService.IsSupportedProgramPeriod(startDate, endDate))
            throw new ArgumentException("Календарь поддерживает программы продолжительностью от 1 до 8 полных недель.", nameof(endDate));
        if (workouts.Any(x => x.Date < startDate || x.Date > endDate))
            throw new ArgumentException("В программе есть занятия вне указанного периода.", nameof(workouts));
        if (workouts.GroupBy(x => x.Date).Any(x => x.Count() > 1))
            throw new ArgumentException("В программе более одной тренировки на одну дату.", nameof(workouts));

        var byDate = workouts.ToDictionary(x => x.Date);
        var totalDays = endDate.DayNumber - startDate.DayNumber + 1;
        var days = new List<CalendarDay>(totalDays);
        for (var offset = 0; offset < totalDays; offset++)
        {
            var date = startDate.AddDays(offset);
            byDate.TryGetValue(date, out var workout);
            days.Add(new CalendarDay(
                date, offset + 1, WorkoutSchedulingService.IsoDayOfWeek(date),
                workout is null ? "Rest" : "Training",
                workout?.Id, workout?.SequenceNumber,
                workout?.DurationMinutes, workout?.Status));
        }
        return Build(days);
    }

    private static CalendarResponse Build(IReadOnlyList<CalendarDay> days)
    {
        var warnings = new List<string>();
        for (var i = 1; i < days.Count; i++)
        {
            if (days[i - 1].Type == "Training" && days[i].Type == "Training")
                warnings.Add($"Тренировки подряд: {days[i - 1].Date:yyyy-MM-dd} и {days[i].Date:yyyy-MM-dd}. Проверьте восстановление и распределение нагрузки.");
        }
        if (days.All(d => d.Type == "Training"))
            warnings.Add("В расписании нет дней отдыха. Рекомендуется предусмотреть восстановление.");
        var trainingCount = days.Count(d => d.Type == "Training");
        return new CalendarResponse(days[0].Date, days[^1].Date,
            days.Count, trainingCount, days.Count - trainingCount, days, warnings);
    }
}
