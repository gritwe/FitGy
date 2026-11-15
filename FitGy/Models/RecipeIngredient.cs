
namespace FitGy.Models;

public class RecipeIngredient
{
    public string? Name { get; set; }
    public int Id { get; set; }

    public string OriginalName { get; set; } = string.Empty;

    public decimal? Quantity { get; set; }

    public string? Unit { get; set; }

    public int SortOrder { get; set; }
    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;
    public int? ProductFoodId { get; set; }
    public ProductFood? ProductFood { get; set; }
}
