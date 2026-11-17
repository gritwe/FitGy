
namespace FitGy.Models;

public class MealItem
{
    public int Id { get; set; }

    // Количество продукта в граммах
    // или количество порций рецепта
    public decimal Quantity { get; set; }

    public string? PlannedRecipeName { get; set; }
    public string? PlannedCookingMethod { get; set; }
    public string? PlannedIngredientsJson { get; set; }
    public decimal? GramsPerPortion { get; set; }
    public decimal? CaloriesPerPortion { get; set; }
    public decimal? ProteinsPerPortion { get; set; }
    public decimal? FatsPerPortion { get; set; }
    public decimal? CarbohydratesPerPortion { get; set; }

    public int MealId { get; set; }
    public Meal Meal { get; set; } = null!;

    // Отдельный продукт (необязательно)
    public int? ProductFoodId { get; set; }
    public ProductFood? ProductFood { get; set; }

    // Готовый рецепт (необязательно)
    public int? ReceptId { get; set; }
    public Recept? Recept { get; set; }
}
