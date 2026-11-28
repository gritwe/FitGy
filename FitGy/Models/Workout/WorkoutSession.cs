namespace FitGy.Models;

public class WorkoutSession
{
    public int Id { get; set; }

    public int WorkoutId { get; set; }
    public Workout Workout { get; set; } = null!;

    public DateTime StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string Status { get; set; } = "InProgress";
    public string? CompletionMode { get; set; }
    public DateTime? PausedAtUtc { get; set; }
    public int TotalPausedSeconds { get; set; }
    public DateTime? RestStartedAtUtc { get; set; }
    public int? RestDurationSeconds { get; set; }
    public int? Rating { get; set; }
    public string? Feedback { get; set; }
}
