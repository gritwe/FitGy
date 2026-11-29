using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public class MealSnapshotHydrator(FitGyDbContext context, RecipeNutritionService nutrition)
{
    public async Task<List<MealItemSnapshot>> LoadPlanItemsAsync(int planId, CancellationToken ct)
    {
        var items = await context.MealItems.AsNoTracking()
            .Where(item => context.Meals.Any(meal => meal.Id == item.MealId && meal.MealPlanId == planId))
            .Select(item => new
            {
                Item = item,
                RecipeName = item.PlannedRecipeName == null
                    ? context.Recepts.Where(recipe => recipe.Id == item.ReceptId)
                        .Select(recipe => recipe.Name).FirstOrDefault()
                    : null
            })
            .ToListAsync(ct);
        var itemIds = items.Select(row => row.Item.Id).ToArray();
        var ingredients = await context.MealItemIngredients.AsNoTracking()
            .Where(ingredient => itemIds.Contains(ingredient.MealItemId))
            .ToListAsync(ct);
        var ingredientsByItem = ingredients.ToLookup(ingredient => ingredient.MealItemId);
        var snapshots = items.Select(row =>
            new MealItemSnapshot(row.Item, ingredientsByItem[row.Item.Id].ToList(), row.RecipeName)).ToList();
        await HydrateItemsAsync(snapshots, ct);
        return snapshots;
    }

    public async Task HydrateForEditAsync(MealItem item, CancellationToken ct, bool persistIngredients = true)
    {
        var query = context.MealItemIngredients.Where(ingredient => ingredient.MealItemId == item.Id);
        if (!persistIngredients)
            query = query.AsNoTracking();
        var ingredients = await query.ToListAsync(ct);
        var hadIngredients = ingredients.Count > 0;
        await HydrateItemsAsync([new MealItemSnapshot(item, ingredients)], ct);
        if (persistIngredients && !hadIngredients)
            context.MealItemIngredients.AddRange(ingredients);
    }

    private async Task HydrateItemsAsync(IReadOnlyList<MealItemSnapshot> snapshots, CancellationToken ct)
    {
        var ingredientsWithoutNutrition = snapshots.SelectMany(snapshot => snapshot.Ingredients)
            .Where(ingredient => ingredient.CaloriesPer100Grams == null)
            .ToArray();
        var legacyItems = snapshots.Where(snapshot => snapshot.Ingredients.Count == 0).ToArray();
        var directProducts = snapshots.Where(snapshot => snapshot.Item.ProductFoodId.HasValue &&
            (snapshot.Ingredients.Count == 0 || snapshot.Item.PlannedRecipeName == null)).ToArray();
        var productIds = ingredientsWithoutNutrition
            .Select(ingredient => ingredient.ProductId)
            .Concat(directProducts.Select(snapshot => snapshot.Item.ProductFoodId!.Value))
            .Distinct().ToArray();
        var products = productIds.Length == 0 ? new Dictionary<int, ProductFood>() :
            await context.ProductFoods.AsNoTracking().Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, ct);
        foreach (var ingredient in ingredientsWithoutNutrition)
        {
            if (!products.TryGetValue(ingredient.ProductId, out var product))
                continue;
            ingredient.CaloriesPer100Grams = product.Calories;
            ingredient.ProteinsPer100Grams = product.Proteins;
            ingredient.FatsPer100Grams = product.Fats;
            ingredient.CarbohydratesPer100Grams = product.Carbohydrates;
        }

        var recipeIds = legacyItems.Where(snapshot => snapshot.Item.ReceptId.HasValue)
            .Select(snapshot => snapshot.Item.ReceptId!.Value).Distinct().ToArray();
        if (recipeIds.Length > 0)
        {
            var recipes = await context.Recepts.AsNoTracking()
                .Where(recipe => recipeIds.Contains(recipe.Id))
                .ToListAsync(ct);
            var itemsByRecipe = legacyItems.ToLookup(snapshot => snapshot.Item.ReceptId);
            var ingredientsByRecipe = await nutrition.LoadIngredientsAsync(recipeIds, ct);
            foreach (var recipe in recipes)
            {
                var composition = new RecipeComposition(recipe, ingredientsByRecipe[recipe.Id].ToArray());
                var result = await nutrition.CalculateAsync(composition, ct);
                if (result.Status != "Complete" || result.CalculatedPerServing == null)
                    continue;
                var ingredients = composition.Ingredients.Select((ingredient, index) => new PlanningIngredient(ingredient.Row.ProductFoodId!.Value,
                        ingredient.Product!.Name, result.IngredientWeightsInOrder[index] / result.Servings!.Value))
                    .ToArray();
                var snapshot = new PlanningRecipe(recipe.Id, recipe.Name, [],
                    ingredients.Sum(i => i.GramsPerPortion), result.CalculatedPerServing, "legacy")
                { Ingredients = ingredients, CookingMethod = recipe.CookingMethod };
                foreach (var mealItem in itemsByRecipe[recipe.Id])
                    mealItem.Ingredients.AddRange(
                        MealSnapshotService.Apply(mealItem.Item, snapshot, mealItem.Item.Quantity).Ingredients);
            }
        }

        foreach (var snapshot in directProducts)
        {
            var item = snapshot.Item;
            var product = products[item.ProductFoodId!.Value];
            item.PlannedRecipeName ??= product.Name;
            if (snapshot.Ingredients.Count != 0)
                continue;
            snapshot.Ingredients.AddRange(
                MealSnapshotService.CreateSnapshot(item, [new(product.Id, product.Name, 1)]).Ingredients);
            item.PlannedRecipeName = product.Name;
            item.CaloriesPerPortion = product.Calories / 100;
            item.ProteinsPerPortion = product.Proteins / 100;
            item.FatsPerPortion = product.Fats / 100;
            item.CarbohydratesPerPortion = product.Carbohydrates / 100;
        }
    }
}
