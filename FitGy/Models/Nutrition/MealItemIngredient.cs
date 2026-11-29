namespace FitGy.Models.Nutrition;

public class MealItemIngredient
{
    public int Id { get; set; }
    public int MealItemId { get; set; }
    public int Position { get; set; }
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal GramsPerPortion { get; set; }
    public decimal? CaloriesPer100Grams { get; set; }
    public decimal? ProteinsPer100Grams { get; set; }
    public decimal? FatsPer100Grams { get; set; }
    public decimal? CarbohydratesPer100Grams { get; set; }
}
