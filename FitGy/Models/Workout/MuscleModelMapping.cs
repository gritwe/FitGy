namespace FitGy.Models;
public sealed class MuscleModelMapping
{
    public string ObjectName { get; set; } = string.Empty;
    public int MuscleId { get; set; }
    public Muscle Muscle { get; set; } = null!;
}
