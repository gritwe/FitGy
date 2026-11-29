using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public record RecipeIngredientDetails(RecipeIngredient Row, ProductFood? Product);

public record RecipeComposition(Recept Recipe, IReadOnlyList<RecipeIngredientDetails> Ingredients);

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
        var recipe = await LoadAsync(receptId, cancellationToken);
        return recipe == null ? null : await CalculateAsync(recipe, cancellationToken);
    }

    public async Task<RecipeComposition?> LoadAsync(int id, CancellationToken ct)
    {
        var recipe = await _context.Recepts.AsNoTracking().SingleOrDefaultAsync(recipe => recipe.Id == id, ct);
        if (recipe == null)
            return null;
        var ingredients = await LoadIngredientsAsync([id], ct);
        return new RecipeComposition(recipe, ingredients[id].ToArray());
    }

    public async Task<ILookup<int, RecipeIngredientDetails>> LoadIngredientsAsync(int[] recipeIds, CancellationToken ct)
    {
        var rows = await (from ingredient in _context.RecipeIngredients.AsNoTracking()
                          where recipeIds.Contains(ingredient.ReceptId)
                          join product in _context.ProductFoods on ingredient.ProductFoodId equals (int?)product.Id into products
                          from product in products.DefaultIfEmpty()
                          orderby ingredient.Id
                          select new RecipeIngredientDetails(ingredient, product)).ToListAsync(ct);
        return rows.ToLookup(detail => detail.Row.ReceptId);
    }

    public async Task<RecipeNutritionResult> CalculateAsync(
        RecipeComposition composition, CancellationToken cancellationToken = default)
    {
        var recept = composition.Recipe;
        decimal calories = 0;
        decimal proteins = 0;
        decimal fats = 0;
        decimal carbohydrates = 0;

        int calculatedIngredients = 0;
        var ingredientWeights = new List<decimal>();
        var missingIngredients = new List<MissingIngredient>();

        foreach (var (ingredient, product) in composition.Ingredients)
        {
            if (product == null ||
                !ingredient.ProductFoodId.HasValue)
            {
                missingIngredients.Add(new MissingIngredient(
                    ingredient.Id,
                    ingredient.Name,
                    "Продукт не сопоставлен"));
                continue;
            }

            var grams = await _weightService.GetAverageWeightInGramsAsync(
                ingredient.ProductFoodId.Value,
                ingredient.Quantity,
                ingredient.QuantityMax,
                ingredient.Unit,
                cancellationToken);

            if (grams == null)
            {
                missingIngredients.Add(new MissingIngredient(
                    ingredient.Id,
                    ingredient.Name,
                    "Неизвестная масса или единица измерения"));
                continue;
            }

            ingredientWeights.Add(grams.Value);
            var factor = grams.Value / 100m;

            calories += product.Calories * factor;
            proteins += product.Proteins * factor;
            fats += product.Fats * factor;
            carbohydrates += product.Carbohydrates * factor;

            calculatedIngredients++;
        }

        var totalIngredients = composition.Ingredients.Count;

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
                missingIngredients)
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
    List<MissingIngredient> MissingIngredients)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<decimal> IngredientWeightsInOrder { get; init; } = [];
}
