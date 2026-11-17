namespace FitGy.Models;

public class Exercise
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ExecutionTechnique { get; set; } = string.Empty;
    public string DifficultyLevel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public string LoadType { get; set; } = string.Empty;
    public bool IsBodyweight { get; set; }
    public ICollection<ExerciseMuscle> ExerciseMuscles { get; set; } = new List<ExerciseMuscle>();
    public ICollection<ExerciseEquipment> ExerciseEquipments { get; set; } = new List<ExerciseEquipment>();
}
