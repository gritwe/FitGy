using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public class RecipeNutritionService
{
    private readonly FitGyDbContext _context;
    private readonly IngredientWeightService _weightService;

    public RecipeNutritionService(
        FitGyDbContext context,
        IngredientWeightService weightService)
    {
        _context = context;
        _weightService = weightService;
    }

    public async Task<RecipeNutritionResult?> CalculateAsync(
        int receptId,
        CancellationToken cancellationToken = default)
    {
        var recept = await _context.Recepts
            .AsNoTracking()
            .Include(r => r.Ingredients)
            .ThenInclude(i => i.ProductFood)
            .FirstOrDefaultAsync(
                r => r.Id == receptId,
                cancellationToken);

        return recept == null ? null : await CalculateAsync(recept, cancellationToken);
    }

    public async Task<RecipeNutritionResult> CalculateAsync(
        Recept recept, CancellationToken cancellationToken = default)
    {

        decimal calories = 0;
        decimal proteins = 0;
        decimal fats = 0;
        decimal carbohydrates = 0;

        int calculatedIngredients = 0;
        var ingredientWeights = new List<decimal>();
        bool isApproximate = false;
        var missingIngredients = new List<MissingIngredient>();

        foreach (var ingredient in recept.Ingredients.OrderBy(i => i.SortOrder).ThenBy(i => i.Id))
        {
            if (ingredient.ProductFood == null ||
                !ingredient.ProductFoodId.HasValue)
            {
                missingIngredients.Add(new MissingIngredient(
                    ingredient.Id,
                    ingredient.OriginalName,
                    "Продукт не сопоставлен"));
                continue;
            }

            var grams = await _weightService.GetWeightRangeInGramsAsync(
                ingredient.ProductFoodId.Value,
                ingredient.Quantity,
                ingredient.QuantityMax,
                ingredient.Unit,
                cancellationToken);

            if (grams == null)
            {
                missingIngredients.Add(new MissingIngredient(
                    ingredient.Id,
                    ingredient.OriginalName,
                    "Неизвестная масса или единица измерения"));
                continue;
            }

            isApproximate |= grams.IsApproximate || grams.MinGrams != grams.MaxGrams;
            ingredientWeights.Add(grams.AverageGrams);
            var factor = grams.AverageGrams / 100m;
            var product = ingredient.ProductFood;

            calories += product.Calories * factor;
            proteins += product.Proteins * factor;
            fats += product.Fats * factor;
            carbohydrates += product.Carbohydrates * factor;

            calculatedIngredients++;
        }

        var totalIngredients = recept.Ingredients.Count;

        var status = calculatedIngredients == 0
            ? "Unavailable"
            : calculatedIngredients == totalIngredients
                ? "Complete"
                : "Partial";

        NutritionValues? perServing = null;

        if (recept.Servings is > 0 && status == "Complete")
        {
            var servings = recept.Servings.Value;

            perServing = new NutritionValues(
                Math.Round(calories / servings, 2),
                Math.Round(proteins / servings, 2),
                Math.Round(fats / servings, 2),
                Math.Round(carbohydrates / servings, 2));
        }

        return new RecipeNutritionResult(
            recept.Id,
            recept.Servings,
            status,
            new NutritionValues(
                Math.Round(calories, 4),
                Math.Round(proteins, 4),
                Math.Round(fats, 4),
                Math.Round(carbohydrates, 4)),
            perServing,
            new NutritionValues(
                recept.Calories,
                recept.Proteins,
                recept.Fats,
                recept.Carbohydrates),
            totalIngredients,
            calculatedIngredients,
            missingIngredients,
            isApproximate)
        {
            IngredientWeightsInOrder = ingredientWeights
        };
    }
}

public record NutritionValues(
    decimal Calories,
    decimal Proteins,
    decimal Fats,
    decimal Carbohydrates);

public record MissingIngredient(
    int IngredientId,
    string Name,
    string Reason);

public record RecipeNutritionResult(
    int ReceptId,
    int? Servings,
    string Status,
    NutritionValues CalculatedTotal,
    NutritionValues? CalculatedPerServing,
    NutritionValues ImportedNutrition,
    int TotalIngredients,
    int CalculatedIngredients,
    List<MissingIngredient> MissingIngredients,
    bool IsApproximate)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<decimal> IngredientWeightsInOrder { get; init; } = [];
}
