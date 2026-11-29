using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public record MealItemSnapshot(MealItem Item, List<MealItemIngredient> Ingredients, string? CatalogName = null);

public static class MealSnapshotService
{
    public static MealItemSnapshot Apply(MealItem item, PlanningRecipe recipe, decimal portions)
    {
        if (recipe.ProductId is int productId)
        {
            item.ProductFoodId = productId;
            item.ReceptId = null;
            item.Quantity = portions * recipe.PortionGrams;
            item.PlannedRecipeName = recipe.Name;
            item.PlannedCookingMethod = recipe.CookingMethod;
            item.GramsPerPortion = 1;
            item.CaloriesPerPortion = recipe.NutritionPerPortion.Calories / recipe.PortionGrams;
            item.ProteinsPerPortion = recipe.NutritionPerPortion.Proteins / recipe.PortionGrams;
            item.FatsPerPortion = recipe.NutritionPerPortion.Fats / recipe.PortionGrams;
            item.CarbohydratesPerPortion = recipe.NutritionPerPortion.Carbohydrates / recipe.PortionGrams;
            return CreateSnapshot(item, recipe.Ingredients.Select(ingredient =>
                ingredient with { GramsPerPortion = ingredient.GramsPerPortion / recipe.PortionGrams }));
        }
        item.ProductFoodId = null;
        item.ReceptId = recipe.RecipeId;
        item.Quantity = portions;
        item.PlannedRecipeName = recipe.Name;
        item.PlannedCookingMethod = recipe.CookingMethod;
        item.GramsPerPortion = recipe.PortionGrams;
        item.CaloriesPerPortion = recipe.NutritionPerPortion.Calories;
        item.ProteinsPerPortion = recipe.NutritionPerPortion.Proteins;
        item.FatsPerPortion = recipe.NutritionPerPortion.Fats;
        item.CarbohydratesPerPortion = recipe.NutritionPerPortion.Carbohydrates;
        return CreateSnapshot(item, recipe.Ingredients);
    }

    public static MealItemSnapshot CreateSnapshot(MealItem item, IEnumerable<PlanningIngredient> ingredients)
    {
        var rows = ingredients.Select((ingredient, position) => new MealItemIngredient
        {
            MealItemId = item.Id,
            Position = position,
            ProductId = ingredient.ProductId,
            Name = ingredient.Name,
            GramsPerPortion = ingredient.GramsPerPortion,
            CaloriesPer100Grams = ingredient.NutritionPer100Grams?.Calories,
            ProteinsPer100Grams = ingredient.NutritionPer100Grams?.Proteins,
            FatsPer100Grams = ingredient.NutritionPer100Grams?.Fats,
            CarbohydratesPer100Grams = ingredient.NutritionPer100Grams?.Carbohydrates
        }).ToList();
        return new(item, rows);
    }

    public static void AddIngredients(FitGyDbContext context, MealItemSnapshot snapshot)
    {
        foreach (var ingredient in snapshot.Ingredients)
            ingredient.MealItemId = snapshot.Item.Id;
        context.MealItemIngredients.AddRange(snapshot.Ingredients);
    }

    public static async Task ReplaceIngredientsAsync(FitGyDbContext context, MealItemSnapshot snapshot, CancellationToken ct)
    {
        await context.MealItemIngredients.Where(ingredient => ingredient.MealItemId == snapshot.Item.Id)
            .ExecuteDeleteAsync(ct);
        AddIngredients(context, snapshot);
    }

    public static NutritionValues? Nutrition(MealItem item) =>
        item.CaloriesPerPortion is decimal calories && item.ProteinsPerPortion is decimal proteins &&
        item.FatsPerPortion is decimal fats && item.CarbohydratesPerPortion is decimal carbs
            ? MealPlanBuilder.Scale(new(calories, proteins, fats, carbs), item.Quantity) : null;

    public static NutritionValues? Sum(IEnumerable<NutritionValues?> values)
    {
        var total = new NutritionValues(0, 0, 0, 0);
        foreach (var value in values)
        {
            if (value == null)
                return null;
            total = new(total.Calories + value.Calories, total.Proteins + value.Proteins,
                total.Fats + value.Fats, total.Carbohydrates + value.Carbohydrates);
        }
        return total;
    }
}
