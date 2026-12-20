namespace FitGy.Models;
public class TrainingSettings
{
    public string UserId { get; set; } = string.Empty;

    public string Goal { get; set; } = "general-fitness";
    public string FitnessLevel { get; set; } = "beginner";
    public string? TrainingLocation { get; set; }
    public int DaysPerWeek { get; set; }
    public int SessionDurationMinutes { get; set; }
    public int[] TrainingDays { get; set; } = [];
    public int[] EquipmentIds { get; set; } = [];
    public int[] ExcludedExerciseIds { get; set; } = [];
    public DateTime UpdatedAtUtc { get; set; }
}
