namespace FitGy.Services;

public sealed class WorkoutSchedulingService
{
    public const int DaysPerWeek = 7;
    public const int DefaultProgramWeeks = 4;
    public const int MaxProgramWeeks = 8;
    public const int ProgramDays = DefaultProgramWeeks * DaysPerWeek;

    public static bool IsValidStartDate(DateOnly startDate, int weeks) =>
        weeks is >= 1 and <= MaxProgramWeeks && startDate != default &&
        startDate.DayNumber <= DateOnly.MaxValue.DayNumber - (weeks * DaysPerWeek - 1);

    public static bool IsSupportedProgramPeriod(DateOnly startDate, DateOnly endDate)
    {
        var totalDays = endDate.DayNumber - startDate.DayNumber + 1;
        return totalDays % DaysPerWeek == 0 && IsValidStartDate(startDate, totalDays / DaysPerWeek);
    }

    public static int IsoDayOfWeek(DateOnly date)
    {
        var day = (int)date.DayOfWeek;
        return day == 0 ? DaysPerWeek : day;
    }

    public IReadOnlyList<DateOnly> Schedule(DateOnly startDate, IReadOnlyCollection<int> trainingDays) =>
        Schedule(startDate, trainingDays, DefaultProgramWeeks);

    public IReadOnlyList<DateOnly> Schedule(DateOnly startDate, IReadOnlyCollection<int> trainingDays, int weeks)
    {
        ArgumentNullException.ThrowIfNull(trainingDays);
        if (weeks is < 1 or > MaxProgramWeeks)
            throw new ArgumentOutOfRangeException(nameof(weeks), "Укажите продолжительность программы от 1 до 8 недель.");
        if (!IsValidStartDate(startDate, weeks))
            throw new ArgumentOutOfRangeException(nameof(startDate), "Некорректная дата начала.");
        if (trainingDays.Count is < 1 or > DaysPerWeek || trainingDays.Any(x => x is < 1 or > DaysPerWeek)
            || trainingDays.Distinct().Count() != trainingDays.Count)
            throw new ArgumentException("Укажите от 1 до 7 уникальных дней недели от 1 до 7.", nameof(trainingDays));

        var chosen = trainingDays.ToHashSet();
        var totalDays = weeks * DaysPerWeek;
        var dates = new List<DateOnly>(weeks * chosen.Count);
        for (var dayIndex = 0; dayIndex < totalDays; dayIndex++)
        {
            var date = startDate.AddDays(dayIndex);
            if (chosen.Contains(IsoDayOfWeek(date))) dates.Add(date);
        }
        return dates;
    }
}
