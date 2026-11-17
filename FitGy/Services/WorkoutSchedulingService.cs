namespace FitGy.Services;

/// <summary>
/// Строит календарные даты занятий из анкеты: 1 = понедельник, 7 = воскресенье.
/// Выбранные пользователем дни не изменяются автоматически.
/// </summary>
public sealed class WorkoutSchedulingService
{
    public const int ProgramDays = 28;

    public static int IsoDayOfWeek(DateOnly date)
    {
        var day = (int)date.DayOfWeek;
        return day == 0 ? 7 : day;
    }

    public IReadOnlyList<DateOnly> Schedule(DateOnly startDate, IReadOnlyCollection<int> trainingDays)
    {
        ArgumentNullException.ThrowIfNull(trainingDays);
        if (startDate == default || startDate > DateOnly.MaxValue.AddDays(-ProgramDays))
            throw new ArgumentOutOfRangeException(nameof(startDate), "Некорректная дата начала.");
        if (trainingDays.Count is < 1 or > 7 || trainingDays.Any(x => x is < 1 or > 7)
            || trainingDays.Distinct().Count() != trainingDays.Count)
            throw new ArgumentException("Укажите от 1 до 7 уникальных дней недели от 1 до 7.", nameof(trainingDays));

        var chosen = trainingDays.ToHashSet();
        var dates = new List<DateOnly>(4 * chosen.Count);
        for (var dayIndex = 0; dayIndex < ProgramDays; dayIndex++)
        {
            var date = startDate.AddDays(dayIndex);
            if (chosen.Contains(IsoDayOfWeek(date))) dates.Add(date);
        }

        // В любом 28-дневном периоде каждый день недели встречается ровно 4 раза.
        if (dates.Count != 4 * chosen.Count)
            throw new InvalidOperationException("Ошибка расчёта частоты тренировок.");
        return dates;
    }
}
