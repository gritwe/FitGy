using static FitGy.Services.ExerciseSelectionService;

namespace FitGy.Services;

public sealed class WorkoutProgressionRules
{
    public sealed record Prescription(int Sets, int Repetitions, int RepetitionsMax, int RestSeconds, int RepsInReserve);

    public static bool SupportsGoal(string goal) =>
        goal is "strength" or "muscle-gain" or "endurance" or "weight-loss" or "general-fitness";

    public Prescription For(string goal, int level, Candidate candidate, bool primary, bool light,
        bool lighterWeek, bool shortSession)
    {
        if (light) return new(1, 8, 12, 60, 4);

        var compound = IsCompound(candidate.Movement);
        var sets = level == 0 || shortSession ? 2 : compound && primary || goal == "muscle-gain" && !compound ? 3 : 2;
        var (min, max, rest) = (goal, compound, candidate.HasExternalLoad) switch
        {
            ("strength", true, true) when level > 0 && primary => (3, 6, 180),
            ("strength", true, _) => (6, 10, 150),
            ("strength", false, _) => (10, 15, 90),
            ("muscle-gain", true, true) when primary && candidate.Difficulty > 0 => (6, 10, 150),
            ("muscle-gain", true, _) => (8, 12, 120),
            ("muscle-gain", false, _) => (10, 20, 90),
            ("endurance", true, _) => (15, 20, 75),
            ("endurance", false, _) => (15, 25, 60),
            (_, true, _) => (8, 12, 120),
            _ => (10, 15, 75)
        };
        return new(lighterWeek ? Math.Max(1, sets - 1) : sets, min, max, rest,
            lighterWeek ? 4 : level == 0 ? 3 : 2);
    }
}
