namespace FitGy.Models.Nutrition;

public class RecipeIngredient
{
    public int Id { get; set; }

    public string? Name { get; set; }

    public string OriginalName { get; set; } = string.Empty;

    public decimal? Quantity { get; set; }
    public decimal? QuantityMax { get; set; }

    public string? Unit { get; set; }
    public string? OriginalUnit { get; set; }

    public int SortOrder { get; set; }

    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;

    public int? ProductFoodId { get; set; }
    public ProductFood? ProductFood { get; set; }
}
