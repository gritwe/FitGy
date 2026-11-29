using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FitGy.Services;

public record PlanningIngredient(int ProductId, string Name, decimal GramsPerPortion, NutritionValues? NutritionPer100Grams = null);

public record PlanningRecipe(
    int RecipeId, string Name, string[] MealTypes, decimal PortionGrams,
    NutritionValues NutritionPerPortion, string Evidence)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<PlanningIngredient> Ingredients { get; init; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public string CookingMethod { get; init; } = string.Empty;

    public string MealRole { get; init; } = "main";
    public string Kind { get; init; } = "generic";
    public int? ProductId { get; init; }
}

public class RecipePlanningService(FitGyDbContext context, RecipeNutritionService nutrition)
{
    public static string[] NormalizeTags(IEnumerable<string>? tags) => (tags ?? [])
        .Where(tag => !string.IsNullOrWhiteSpace(tag))
        .Select(tag => tag.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant())
        .Distinct(StringComparer.Ordinal)
        .Order(StringComparer.Ordinal)
        .ToArray();

    public static bool Allows(
    RecipeComposition composition,
    NutritionSettings settings)
    {
        var excluded = settings.ExcludedProductIds.ToHashSet();

        return composition.Ingredients.Count > 0
            && composition.Ingredients.All(ingredient =>
                ingredient.Row.ProductFoodId is int id
                && !excluded.Contains(id));
    }

    public async Task<IReadOnlyList<PlanningRecipe>> GetCandidatesAsync(
        NutritionSettings settings, CancellationToken cancellationToken = default)
    {
        var reviewed = await (from review in context.RecipePlanningReviews.AsNoTracking()
                              join recipe in context.Recepts on review.ReceptId equals recipe.Id orderby review.ReceptId
                              select new { Review = review, Recipe = recipe }).ToListAsync(cancellationToken);
        var reviewedIds = reviewed.Select(row => row.Review.ReceptId).ToArray();
        var reviewedIngredients = await nutrition.LoadIngredientsAsync(reviewedIds, cancellationToken);

        var candidates = new List<PlanningRecipe>();
        foreach (var row in reviewed)
        {
            var review = row.Review;
            var recipe = row.Recipe;
            var composition = new RecipeComposition(recipe, reviewedIngredients[recipe.Id].ToArray());
            if (!Allows(composition, settings))
                continue;

            var result = await nutrition.CalculateAsync(composition, cancellationToken);
            if (!CanReview(result) || review.Fingerprint != Fingerprint(composition, result))
                continue;

            var kind = DishClassification.Kind(recipe.Name, recipe.SourceCategory);
            candidates.Add(new PlanningRecipe(review.ReceptId, recipe.Name, review.MealTypes,
                review.CookedYieldGrams / result.Servings!.Value, result.CalculatedPerServing!, review.Evidence)
            {
                Kind = kind,
                MealRole = DishClassification.Role(kind),
                CookingMethod = recipe.CookingMethod,
                Ingredients = composition.Ingredients.Select((ingredient, index) => new PlanningIngredient(ingredient.Row.ProductFoodId!.Value,
                        ingredient.Product!.Name, result.IngredientWeightsInOrder[index] / result.Servings!.Value,
                        new NutritionValues(ingredient.Product.Calories, ingredient.Product.Proteins,
                            ingredient.Product.Fats, ingredient.Product.Carbohydrates)))
                    .ToArray()
            });
        }

        var imported = await context.Recepts.AsNoTracking()
            .Where(recipe => !reviewedIds.Contains(recipe.Id))
            .ToListAsync(cancellationToken);
        var importedIngredients = await nutrition.LoadIngredientsAsync(imported.Select(recipe => recipe.Id).ToArray(), cancellationToken);
        foreach (var recipe in imported)
        {
            var composition = new RecipeComposition(recipe, importedIngredients[recipe.Id].ToArray());
            var result = await nutrition.CalculateAsync(composition, cancellationToken);
            var candidate = CatalogPreparation.Prepare(composition, result, settings);
            if (candidate != null)
                candidates.Add(candidate);
        }
        var tea = await context.ProductFoods.AsNoTracking().Where(product =>
            product.Name == "Чай чёрный заваренный без добавок").SingleOrDefaultAsync(cancellationToken);
        if (tea != null && !settings.ExcludedProductIds.Contains(tea.Id))
        {
            var values = new NutritionValues(tea.Calories, tea.Proteins, tea.Fats, tea.Carbohydrates);
            candidates.Add(new PlanningRecipe(-tea.Id, tea.Name, ["breakfast", "lunch", "dinner", "snack"],
                250, MealPlanBuilder.Scale(values, 2.5m), "Карточка готового напитка на 100 г")
            {
                MealRole = "drink", Kind = "drink", ProductId = tea.Id,
                CookingMethod = "Заварите чай без сахара и молока. Количество указано для готового напитка.",
                Ingredients = [new PlanningIngredient(tea.Id, tea.Name, 250, values)]
            });
        }
        return candidates;
    }

    public static bool CanReview(RecipeNutritionResult result) =>
        result is
        {
            Status: "Complete",
            Servings: > 0,
            CalculatedPerServing.Calories: > 0
        };

    public static bool IsMealType(string type) => type is "breakfast" or "lunch" or "dinner" or "snack";

    public static string Fingerprint(RecipeComposition composition, RecipeNutritionResult result)
    {
        var recipe = composition.Recipe;
        var shape = new
        {
            recipe.Name, recipe.Description, recipe.CookingMethod, recipe.Servings,
            Ingredients = composition.Ingredients.Select(i => new
            {
                i.Row.Name, i.Row.ProductFoodId, i.Row.Quantity, i.Row.QuantityMax, i.Row.Unit,
                Product = i.Product == null ? null : new
                {
                    i.Product.Name, i.Product.Category, i.Product.Calories, i.Product.Proteins,
                    i.Product.Fats, i.Product.Carbohydrates
                }
            }),
            result.IngredientWeightsInOrder
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(shape)));
    }
}
