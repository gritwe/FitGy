namespace FitGy.Models;

public class WorkoutProgram
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Goal { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int WorkoutsPerWeek { get; set; }
    public string Status { get; set; } = string.Empty;
}
