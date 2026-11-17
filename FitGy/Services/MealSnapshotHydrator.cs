using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FitGy.Services;

public class MealSnapshotHydrator(FitGyDbContext context, RecipeNutritionService nutrition)
{
    public async Task Hydrate(MealItem item, CancellationToken ct)
    {
        if (item.PlannedIngredientsJson != null)
        {
            var saved = MealSnapshotService.Ingredients(item);
            if (saved.All(ingredient => ingredient.NutritionPer100Grams != null))
                return;
            var ids = saved.Select(ingredient => ingredient.ProductId).Distinct().ToArray();
            var products = await context.ProductFoods.AsNoTracking().Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);
            item.PlannedIngredientsJson = JsonSerializer.Serialize(saved.Select(ingredient =>
                ingredient.NutritionPer100Grams != null || !products.ContainsKey(ingredient.ProductId)
                    ? ingredient : ingredient with
                    {
                        NutritionPer100Grams = new NutritionValues(products[ingredient.ProductId].Calories,
                            products[ingredient.ProductId].Proteins, products[ingredient.ProductId].Fats,
                            products[ingredient.ProductId].Carbohydrates)
                    }));
            return;
        }

        if (item.ReceptId is int recipeId)
        {
            var recipe = await context.Recepts.AsNoTracking().Include(recipe => recipe.Ingredients)
                .ThenInclude(ingredient => ingredient.ProductFood)
                .SingleOrDefaultAsync(recipe => recipe.Id == recipeId, ct);
            if (recipe == null)
                return;
            var result = await nutrition.CalculateAsync(recipe, ct);
            if (result.Status != "Complete" || result.CalculatedPerServing == null)
                return;
            var ingredients = recipe.Ingredients.OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                .Select((ingredient, index) => new PlanningIngredient(ingredient.ProductFoodId!.Value,
                    ingredient.ProductFood!.Name, result.IngredientWeightsInOrder[index] / result.Servings!.Value)).ToArray();
            MealSnapshotService.Apply(item, new PlanningRecipe(recipeId, recipe.Name, [],
                ingredients.Sum(i => i.GramsPerPortion), result.CalculatedPerServing, "legacy")
            { Ingredients = ingredients, CookingMethod = recipe.CookingMethod }, item.Quantity);
        }
        else if (item.ProductFoodId is int productId)
        {
            var product = item.ProductFood ?? await context.ProductFoods.AsNoTracking().SingleAsync(p => p.Id == productId, ct);
            item.ProductFood = product;
            item.PlannedIngredientsJson = JsonSerializer.Serialize(new[] { new PlanningIngredient(productId, product.Name, 1) });
            item.PlannedRecipeName = product.Name;
            item.CaloriesPerPortion = product.Calories / 100;
            item.ProteinsPerPortion = product.Proteins / 100;
            item.FatsPerPortion = product.Fats / 100;
            item.CarbohydratesPerPortion = product.Carbohydrates / 100;
        }
    }
}
