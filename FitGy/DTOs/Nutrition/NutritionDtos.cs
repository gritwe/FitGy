using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public class WeightRequest
{
    [Range(10, 5000)]
    public decimal Grams { get; set; }
}

public class PortionRequest
{
    [Range(0.5, 10)]
    public decimal Portions { get; set; }
}

public class RecipeRequest
{
    public int? RecipeId { get; set; }

    [Range(0.5, 10)]
    public decimal Portions { get; set; } = 1;
}

public class IngredientRequest
{
    public int ProductId { get; set; }

    [Range(typeof(decimal), "0", "5000", MinimumIsExclusive = true, ParseLimitsInInvariantCulture = true)]
    public decimal GramsPerPortion { get; set; }
}

public class IngredientsRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public IngredientRequest[] Ingredients { get; set; } = [];
}

public class StatusRequest
{
    [Required]
    public string Status { get; set; } = string.Empty;
}