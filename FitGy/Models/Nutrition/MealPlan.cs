namespace FitGy.Models.Nutrition;

public class MealPlan
{
    public int Id { get; set; }
    public string Goal { get; set; } = string.Empty;
    public int DailyCalories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? UserId { get; set; }
    public string? GenerationKey { get; set; }
}
