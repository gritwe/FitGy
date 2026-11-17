namespace FitGy.Models;

public class Meal
{
    public int Id { get; set; }
    public string MealType { get; set; } = string.Empty;
    public TimeOnly Time { get; set; }
    public DateOnly Date { get; set; }

    public string ConsumptionStatus { get; set; } = "planned";
    public DateTime? MarkedAtUtc { get; set; }

    public int MealPlanId { get; set; }
    public MealPlan MealPlan { get; set; } = null!;
}