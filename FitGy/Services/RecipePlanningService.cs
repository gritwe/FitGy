using FitGy.Data;
using FitGy.Models;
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

    public static bool Allows(RecipePlanningReview review, NutritionSettings settings)
    {
        var present = NormalizeTags(review.PresentAllergens).ToHashSet(StringComparer.Ordinal);
        var absent = NormalizeTags(review.VerifiedAbsentAllergens).ToHashSet(StringComparer.Ordinal);
        var restrictions = NormalizeTags(review.VerifiedRestrictions).ToHashSet(StringComparer.Ordinal);
        var excluded = settings.ExcludedProductIds.ToHashSet();

        return NormalizeTags(settings.Allergens).All(tag => !present.Contains(tag) && absent.Contains(tag))
            && NormalizeTags(settings.Restrictions).All(restrictions.Contains)
            && review.Recept.Ingredients.Count > 0
            && review.Recept.Ingredients.All(ingredient =>
                ingredient.ProductFoodId is int id && !excluded.Contains(id));
    }

    public async Task<IReadOnlyList<PlanningRecipe>> GetCandidatesAsync(
        NutritionSettings settings, CancellationToken cancellationToken = default)
    {
        var reviewed = await context.RecipePlanningReviews.AsNoTracking()
            .Include(review => review.Recept).ThenInclude(recipe => recipe.Ingredients)
            .ThenInclude(ingredient => ingredient.ProductFood)
            .OrderBy(review => review.ReceptId)
            .ToListAsync(cancellationToken);

        var candidates = new List<PlanningRecipe>();
        foreach (var review in reviewed)
        {
            if (!Allows(review, settings))
                continue;

            var result = await nutrition.CalculateAsync(review.Recept, cancellationToken);
            if (!CanReview(result) || review.Fingerprint != Fingerprint(review.Recept, result))
                continue;

            candidates.Add(new PlanningRecipe(review.ReceptId, review.Recept.Name, review.MealTypes,
                review.CookedYieldGrams / result.Servings!.Value, result.CalculatedPerServing!, review.Evidence)
            {
                Kind = DishClassification.Kind(review.Recept.Name, review.Recept.SourceCategory),
                MealRole = DishClassification.Role(DishClassification.Kind(review.Recept.Name, review.Recept.SourceCategory)),
                CookingMethod = review.Recept.CookingMethod,
                Ingredients = review.Recept.Ingredients.OrderBy(ingredient => ingredient.SortOrder)
                    .ThenBy(ingredient => ingredient.Id)
                    .Select((ingredient, index) => new PlanningIngredient(ingredient.ProductFoodId!.Value,
                        ingredient.ProductFood!.Name, result.IngredientWeightsInOrder[index] / result.Servings!.Value,
                        new NutritionValues(ingredient.ProductFood.Calories, ingredient.ProductFood.Proteins,
                            ingredient.ProductFood.Fats, ingredient.ProductFood.Carbohydrates)))
                    .ToArray()
            });
        }

        var imported = await context.Recepts.AsNoTracking()
            .Where(recipe => recipe.SourceCategory != "fitgy-starter")
            .Include(recipe => recipe.Ingredients).ThenInclude(ingredient => ingredient.ProductFood)
            .ToListAsync(cancellationToken);
        var reviewedIds = reviewed.Select(review => review.ReceptId).ToHashSet();
        foreach (var recipe in imported)
        {
            if (reviewedIds.Contains(recipe.Id))
                continue;
            var result = await nutrition.CalculateAsync(recipe, cancellationToken);
            var candidate = CatalogPreparation.Prepare(recipe, result, settings);
            if (candidate != null)
                candidates.Add(candidate);
        }
        if (NormalizeTags(settings.Allergens).Length == 0 && NormalizeTags(settings.Restrictions).Length == 0)
        {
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
        }
        return candidates;
    }

    public static bool CanReview(RecipeNutritionResult result) =>
        result is { Status: "Complete", Servings: > 0, IsApproximate: false,
            CalculatedPerServing.Calories: > 0 };

    public static bool IsMealType(string type) => type is "breakfast" or "lunch" or "dinner" or "snack";

    public static string Fingerprint(Recept recipe, RecipeNutritionResult result)
    {
        var shape = new
        {
            recipe.Name, recipe.Description, recipe.CookingMethod, recipe.Servings,
            Ingredients = recipe.Ingredients.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => new
            {
                i.OriginalName, i.ProductFoodId, i.Quantity, i.QuantityMax, i.Unit,
                Product = i.ProductFood == null ? null : new
                {
                    i.ProductFood.Name, i.ProductFood.Category, i.ProductFood.Calories, i.ProductFood.Proteins,
                    i.ProductFood.Fats, i.ProductFood.Carbohydrates
                }
            }),
            result.IngredientWeightsInOrder
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(shape)));
    }
}
