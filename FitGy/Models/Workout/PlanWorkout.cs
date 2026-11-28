namespace FitGy.Models;

public class PlanWorkout
{
    public int Id { get; set; }

    public int Sets { get; set; }

    public int Repetitions { get; set; }

    public int? RepetitionsMax { get; set; }

    public int? RepsInReserve { get; set; }

    public decimal? Weight { get; set; }

    public int Order { get; set; }

    public int RestSeconds { get; set; } = 90;

    public bool IsWarmup { get; set; }

    public string? Notes { get; set; }

    public int WorkoutId { get; set; }

    public Workout Workout { get; set; } = null!;

    public int ExerciseId { get; set; }

    public Exercise Exercise { get; set; } = null!;
}
