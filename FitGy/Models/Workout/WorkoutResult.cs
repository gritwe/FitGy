namespace FitGy.Models;

public class WorkoutResult
{
    public int Id { get; set; }

    public int Sets { get; set; }

    public int Repetitions { get; set; }

    public decimal Weight { get; set; }

    public int DurationSeconds { get; set; }

    public int WorkoutId { get; set; }

    public Workout Workout { get; set; } = null!;

    public int ExerciseId { get; set; }

    public Exercise Exercise { get; set; } = null!;

    public int? WorkoutSessionId { get; set; }

    public void UpdateTotals(IEnumerable<WorkoutSet> sets)
    {
        var completed = sets.Where(set => set.IsCompleted).ToArray();
        Sets = completed.Length;
        Repetitions = completed.Sum(set => set.Repetitions);
        Weight = completed.Select(set => set.Weight).Max() ?? 0m;
        DurationSeconds = completed.Sum(set => set.DurationSeconds ?? 0);
    }
}
