namespace FitGy.Models.Nutrition;

public class RecipeIngredient
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal? Quantity { get; set; }
    public decimal? QuantityMax { get; set; }
    public string? Unit { get; set; }
    public int ReceptId { get; set; }
    public int? ProductFoodId { get; set; }
}
