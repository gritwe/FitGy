using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public class RecipeIngredientRequest
{
    public string Name { get; set; } = string.Empty;
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public int? ProductFoodId { get; set; }
    public decimal? QuantityMax { get; set; }
}

public class UpdateReceptRequest
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CookingMethod { get; set; } = string.Empty;
    public int CookingTimeMinutes { get; set; }
    public decimal Calories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }
    public List<RecipeIngredientRequest>? Ingredients { get; set; }
    public string? SourceCategory { get; set; }

    [Range(1, 1000)]
    public int? Servings { get; set; }
}

public class RecipeIngredientResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal? Quantity { get; set; }
    public string? Unit { get; set; }
    public int? ProductFoodId { get; set; }
    public string? ProductName { get; set; }
    public decimal? QuantityMax { get; set; }
}

public class ReceptResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CookingMethod { get; set; } = string.Empty;
    public int CookingTimeMinutes { get; set; }
    public decimal Calories { get; set; }
    public decimal Proteins { get; set; }
    public decimal Fats { get; set; }
    public decimal Carbohydrates { get; set; }
    public List<RecipeIngredientResponse> Ingredients { get; set; } = [];
    public string? SourceCategory { get; set; }
    public int? Servings { get; set; }
}