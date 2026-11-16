namespace FitGy.Models;

public class RecipeNutritionCalculation
{
    public int Id { get; set; }
    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;
    public decimal Calories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }
    public int TotalIngredients { get; set; }
    public int CalculatedIngredients { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? MissingIngredientsJson { get; set; }
    public DateTime CalculatedAtUtc { get; set; }
    public bool IsStale { get; set; }
}