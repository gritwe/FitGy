using FitGy.Models;

namespace FitGy.Services;

/// <summary>
/// Календарь представляет все 28 дней, включая дни отдыха, без создания записей Workout.
/// </summary>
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

    public CalendarResponse Preview(DateOnly startDate, TrainingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.DaysPerWeek is < 1 or > 7 || settings.SessionDurationMinutes is < 15 or > 180
            || settings.TrainingDays is null || settings.TrainingDays.Length != settings.DaysPerWeek)
            throw new ArgumentException("Анкета тренировок содержит некорректное расписание.", nameof(settings));

        var workoutDates = _scheduling.Schedule(startDate, settings.TrainingDays);
        var trainingSet = workoutDates.ToHashSet();
        var days = new List<CalendarDay>(WorkoutSchedulingService.ProgramDays);
        var sequence = 0;
        for (var offset = 0; offset < WorkoutSchedulingService.ProgramDays; offset++)
        {
            var date = startDate.AddDays(offset);
            var training = trainingSet.Contains(date);
            days.Add(new CalendarDay(
                date, offset + 1, WorkoutSchedulingService.IsoDayOfWeek(date),
                training ? "Training" : "Rest",
                null, training ? ++sequence : null,
                training ? settings.SessionDurationMinutes : null, null));
        }
        return Build(startDate, days);
    }

    public CalendarResponse FromSavedProgram(DateOnly startDate, IReadOnlyList<Workout> workouts)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        if (startDate == default || startDate > DateOnly.MaxValue.AddDays(-WorkoutSchedulingService.ProgramDays))
            throw new ArgumentOutOfRangeException(nameof(startDate));

        var endDate = startDate.AddDays(WorkoutSchedulingService.ProgramDays - 1);
        if (workouts.Any(x => x.Date < startDate || x.Date > endDate))
            throw new ArgumentException("В программе есть занятия вне 28-дневного периода.", nameof(workouts));
        if (workouts.GroupBy(x => x.Date).Any(x => x.Count() > 1))
            throw new ArgumentException("В программе более одной тренировки на одну дату.", nameof(workouts));

        var byDate = workouts.ToDictionary(x => x.Date);
        var days = new List<CalendarDay>(WorkoutSchedulingService.ProgramDays);
        for (var offset = 0; offset < WorkoutSchedulingService.ProgramDays; offset++)
        {
            var date = startDate.AddDays(offset);
            byDate.TryGetValue(date, out var workout);
            days.Add(new CalendarDay(
                date, offset + 1, WorkoutSchedulingService.IsoDayOfWeek(date),
                workout is null ? "Rest" : "Training",
                workout?.Id, workout?.SequenceNumber,
                workout?.DurationMinutes, workout?.Status));
        }
        return Build(startDate, days);
    }

    private static CalendarResponse Build(DateOnly startDate, IReadOnlyList<CalendarDay> days)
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
        return new CalendarResponse(startDate, startDate.AddDays(WorkoutSchedulingService.ProgramDays - 1),
            WorkoutSchedulingService.ProgramDays, trainingCount,
            WorkoutSchedulingService.ProgramDays - trainingCount, days, warnings);
    }
}
