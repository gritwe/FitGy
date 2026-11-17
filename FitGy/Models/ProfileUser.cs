namespace FitGy.Models;

public class ProfileUser
{
    public int Id { get; set; }
    public decimal Height { get; set; }
    public decimal Weight { get; set; }
    public string FitnessLevel { get; set; } = string.Empty;
    public string? TrainingGoal { get; set; }
    public int TrainingFrequency { get; set; }
    public string AvailableEquipment { get; set; } = string.Empty;
    public string Restrictions { get; set; } = string.Empty;
    public string Preferences { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public User User { get; set; } = null!;
}
