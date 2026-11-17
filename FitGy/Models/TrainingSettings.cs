namespace FitGy.Models;

/// <summary>
/// Отдельная анкета для генерации тренировок. Дни недели: 1 = понедельник, 7 = воскресенье.
/// </summary>
public class TrainingSettings
{
    public string UserId { get; set; } = string.Empty;
    public User User { get; set; } = null!;

    public string Goal { get; set; } = "general-fitness";
    public string FitnessLevel { get; set; } = "beginner";
    public int DaysPerWeek { get; set; }
    public int SessionDurationMinutes { get; set; }
    public int[] TrainingDays { get; set; } = [];
    public int[] EquipmentIds { get; set; } = [];
    public string[] Restrictions { get; set; } = [];
    public DateTime UpdatedAtUtc { get; set; }
}
