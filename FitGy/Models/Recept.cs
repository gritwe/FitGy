
namespace FitGy.Models;

public class Recept
{
    public int Id { get; set; }
    public string? SourceLink { get; set; }
    public string? SourceCategory { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CookingMethod { get; set; } = string.Empty;

    public int CookingTimeMinutes { get; set; }
    // Количество порций.
    // null означает, что количество порций неизвестно.
    public int? Servings { get; set; }

    public decimal Calories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }

    // Ингредиенты рецепта
    public ICollection<RecipeIngredient> Ingredients { get; set; }
        = new List<RecipeIngredient>();
}
