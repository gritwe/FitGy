namespace FitGy.Models.Nutrition;

public class NutritionSettings
{
    public string UserId { get; set; } = string.Empty;
    public string Goal { get; set; } = "maintenance";
    public string ActivityLevel { get; set; } = "training-frequency";
    public int[] PreferredProductIds { get; set; } = [];
    public int[] ExcludedProductIds { get; set; } = [];
    public int DailyCalories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }
    public DateTime CalculatedTime { get; set; }
}
