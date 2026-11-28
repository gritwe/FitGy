using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FitGy.Services;

public class MealSnapshotHydrator(FitGyDbContext context, RecipeNutritionService nutrition)
{
    public async Task<List<MealItem>> LoadPlanItemsAsync(int planId, CancellationToken ct)
    {
        var items = await context.MealItems.AsNoTracking()
            .Where(item => context.Meals.Any(meal => meal.Id == item.MealId && meal.MealPlanId == planId))
            .Include(item => item.Recept)
            .Include(item => item.ProductFood)
            .ToListAsync(ct);
        await HydrateItemsAsync(items, ct);
        return items;
    }

    public Task Hydrate(MealItem item, CancellationToken ct) => HydrateItemsAsync([item], ct);

    private async Task HydrateItemsAsync(IReadOnlyList<MealItem> items, CancellationToken ct)
    {
        var savedIngredients = items.Where(item => item.PlannedIngredientsJson != null)
            .Select(item => (Item: item, Ingredients: MealSnapshotService.Ingredients(item)))
            .Where(entry => entry.Ingredients.Any(ingredient => ingredient.NutritionPer100Grams == null))
            .ToArray();
        var legacyItems = items.Where(item => item.PlannedIngredientsJson == null).ToArray();
        var productIds = savedIngredients.SelectMany(entry => entry.Ingredients)
            .Where(ingredient => ingredient.NutritionPer100Grams == null)
            .Select(ingredient => ingredient.ProductId)
            .Concat(legacyItems.Where(item => item.ProductFoodId.HasValue && item.ProductFood == null)
                .Select(item => item.ProductFoodId!.Value))
            .Distinct().ToArray();
        var products = productIds.Length == 0 ? new Dictionary<int, ProductFood>() :
            await context.ProductFoods.AsNoTracking().Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, ct);
        foreach (var (item, ingredients) in savedIngredients)
        {
            item.PlannedIngredientsJson = JsonSerializer.Serialize(ingredients.Select(ingredient =>
                ingredient.NutritionPer100Grams == null && products.TryGetValue(ingredient.ProductId, out var product)
                    ? ingredient with { NutritionPer100Grams = ProductNutrition(product) }
                    : ingredient));
        }

        var recipeIds = legacyItems.Where(item => item.ReceptId.HasValue)
            .Select(item => item.ReceptId!.Value).Distinct().ToArray();
        if (recipeIds.Length > 0)
        {
            var recipes = await context.Recepts.AsNoTracking()
                .Where(recipe => recipeIds.Contains(recipe.Id))
                .Include(recipe => recipe.Ingredients)
                .ThenInclude(ingredient => ingredient.ProductFood)
                .ToListAsync(ct);
            var itemsByRecipe = legacyItems.ToLookup(item => item.ReceptId);
            foreach (var recipe in recipes)
            {
                var result = await nutrition.CalculateAsync(recipe, ct);
                if (result.Status != "Complete" || result.CalculatedPerServing == null)
                    continue;
                var ingredients = recipe.Ingredients.OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                    .Select((ingredient, index) => new PlanningIngredient(ingredient.ProductFoodId!.Value,
                        ingredient.ProductFood!.Name, result.IngredientWeightsInOrder[index] / result.Servings!.Value))
                    .ToArray();
                var snapshot = new PlanningRecipe(recipe.Id, recipe.Name, [],
                    ingredients.Sum(i => i.GramsPerPortion), result.CalculatedPerServing, "legacy")
                { Ingredients = ingredients, CookingMethod = recipe.CookingMethod };
                foreach (var item in itemsByRecipe[recipe.Id])
                    MealSnapshotService.Apply(item, snapshot, item.Quantity);
            }
        }

        foreach (var item in legacyItems)
        {
            if (item.ProductFoodId is not int productId)
                continue;
            var product = item.ProductFood ?? products[productId];
            item.ProductFood = product;
            item.PlannedIngredientsJson = JsonSerializer.Serialize(new[] { new PlanningIngredient(productId, product.Name, 1) });
            item.PlannedRecipeName = product.Name;
            item.CaloriesPerPortion = product.Calories / 100;
            item.ProteinsPerPortion = product.Proteins / 100;
            item.FatsPerPortion = product.Fats / 100;
            item.CarbohydratesPerPortion = product.Carbohydrates / 100;
        }
    }

    private static NutritionValues ProductNutrition(ProductFood product) =>
        new(product.Calories, product.Proteins, product.Fats, product.Carbohydrates);
}
