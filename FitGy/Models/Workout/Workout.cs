namespace FitGy.Models;

public class Workout
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public bool IsRecovery { get; set; }
    public DateOnly Date { get; set; }
    public int DurationMinutes { get; set; }
    public int SequenceNumber { get; set; }
    public string Status { get; set; } = string.Empty;
    public int WorkoutProgramId { get; set; }
    public WorkoutProgram WorkoutProgram { get; set; } = null!;
}
