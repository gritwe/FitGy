namespace FitGy.Models;

public class NutritionSettings
{
    public string UserId { get; set; } = string.Empty;
    public User User { get; set; } = null!;
    public string Goal { get; set; } = "maintenance";
    public string ActivityLevel { get; set; } = "training-frequency";
    public string[] Preferences { get; set; } = [];
    public int[] ExcludedProductIds { get; set; } = [];
    public string[] Allergens { get; set; } = [];
    public string[] Restrictions { get; set; } = [];
    public int DailyCalories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }
    public DateTime CalculatedAtUtc { get; set; }
}
