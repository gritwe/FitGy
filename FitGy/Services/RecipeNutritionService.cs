
using System.Text.Json;
using FitGy.Data;
using FitGy.Models;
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

        if (recept == null)
            return null;

        decimal calories = 0;
        decimal proteins = 0;
        decimal fats = 0;
        decimal carbohydrates = 0;

        int calculatedIngredients = 0;
        var missingIngredients = new List<MissingIngredient>();

        foreach (var ingredient in recept.Ingredients.OrderBy(i => i.SortOrder))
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

            var grams = await _weightService.GetWeightInGramsAsync(
                ingredient.ProductFoodId.Value,
                ingredient.Quantity,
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

            var factor = grams.Value / 100m;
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

        var calculation = await _context.RecipeNutritionCalculations
            .FirstOrDefaultAsync(
                x => x.ReceptId == receptId,
                cancellationToken);

        if (calculation == null)
        {
            calculation = new RecipeNutritionCalculation
            {
                ReceptId = receptId
            };

            _context.RecipeNutritionCalculations.Add(calculation);
        }

        calculation.Calories = Math.Round(calories, 4);
        calculation.Proteins = Math.Round(proteins, 4);
        calculation.Fats = Math.Round(fats, 4);
        calculation.Carbohydrates = Math.Round(carbohydrates, 4);
        calculation.TotalIngredients = totalIngredients;
        calculation.CalculatedIngredients = calculatedIngredients;
        calculation.Status = status;
        calculation.MissingIngredientsJson =
            missingIngredients.Count == 0
                ? null
                : JsonSerializer.Serialize(missingIngredients);
        calculation.CalculatedAtUtc = DateTime.UtcNow;
        calculation.IsStale = false;

        await _context.SaveChangesAsync(cancellationToken);

        NutritionValues? perServing = null;

        if (recept.Servings is > 0 && status != "Unavailable")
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
                calculation.Calories,
                calculation.Proteins,
                calculation.Fats,
                calculation.Carbohydrates),
            perServing,
            new NutritionValues(
                recept.Calories,
                recept.Proteins,
                recept.Fats,
                recept.Carbohydrates),
            totalIngredients,
            calculatedIngredients,
            missingIngredients);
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
    List<MissingIngredient> MissingIngredients);
