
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

    public WorkoutSession? WorkoutSession { get; set; }
}
