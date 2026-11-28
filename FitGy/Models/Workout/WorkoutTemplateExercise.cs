namespace FitGy.Models;

public sealed class WorkoutTemplateExercise
{
    public int Id { get; set; }
    public int WorkoutTemplateId { get; set; }
    public int ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;
    public int Order { get; set; }
    public int Sets { get; set; }
    public int Repetitions { get; set; }
    public int? RepetitionsMax { get; set; }
    public int? RepsInReserve { get; set; }
    public decimal? Weight { get; set; }
    public int RestSeconds { get; set; }
    public bool IsWarmup { get; set; }
    public string? Notes { get; set; }
}
