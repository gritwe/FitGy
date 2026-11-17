namespace FitGy.Services;

/// <summary>Простая безопасная стартовая прогрессия без предположений о рабочих весах.</summary>
public sealed class WorkoutProgressionRules
{
    public sealed record Prescription(int Sets, int Repetitions, int RestSeconds);

    public Prescription For(string goal, string level, int weekNumber)
    {
        if (weekNumber is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(weekNumber));

        var sets = level switch
        {
            "beginner" => 2,
            "intermediate" => 3,
            "advanced" => 4,
            _ => throw new ArgumentException("Неизвестный уровень подготовки.", nameof(level))
        };
        var (reps, rest) = goal switch
        {
            "strength" => (6, 150),
            "muscle-gain" => (10, 90),
            "endurance" => (15, 60),
            "weight-loss" => (12, 75),
            "general-fitness" => (10, 90),
            _ => throw new ArgumentException("Неизвестная цель.", nameof(goal))
        };
        // Увеличиваем только целевые повторы, не назначаем невыверенный вес.
        return new Prescription(sets, Math.Min(20, reps + weekNumber - 1), rest);
    }
}
