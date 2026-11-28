namespace FitGy.Models;

public class WorkoutSet
{
    public int Id { get; set; }
    public int WorkoutResultId { get; set; }

    public int SetNumber { get; set; }
    public int Repetitions { get; set; }
    public int? RepsInReserve { get; set; }
    public decimal? Weight { get; set; }
    public int? DurationSeconds { get; set; }
    public bool IsCompleted { get; set; }
}
