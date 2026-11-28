using FitGy.Models.Nutrition;
using System.Text.Json;

namespace FitGy.Services;

public static class MealSnapshotService
{
    public static void Apply(MealItem item, PlanningRecipe recipe, decimal portions)
    {
        if (recipe.ProductId is int productId)
        {
            item.ProductFoodId = productId;
            item.ReceptId = null;
            item.Quantity = portions * recipe.PortionGrams;
            item.PlannedRecipeName = recipe.Name;
            item.PlannedCookingMethod = recipe.CookingMethod;
            item.PlannedIngredientsJson = JsonSerializer.Serialize(recipe.Ingredients.Select(ingredient =>
                ingredient with { GramsPerPortion = ingredient.GramsPerPortion / recipe.PortionGrams }));
            item.GramsPerPortion = 1;
            item.CaloriesPerPortion = recipe.NutritionPerPortion.Calories / recipe.PortionGrams;
            item.ProteinsPerPortion = recipe.NutritionPerPortion.Proteins / recipe.PortionGrams;
            item.FatsPerPortion = recipe.NutritionPerPortion.Fats / recipe.PortionGrams;
            item.CarbohydratesPerPortion = recipe.NutritionPerPortion.Carbohydrates / recipe.PortionGrams;
            return;
        }
        item.ProductFoodId = null;
        item.ReceptId = recipe.RecipeId;
        item.Quantity = portions;
        item.PlannedRecipeName = recipe.Name;
        item.PlannedCookingMethod = recipe.CookingMethod;
        item.PlannedIngredientsJson = JsonSerializer.Serialize(recipe.Ingredients);
        item.GramsPerPortion = recipe.PortionGrams;
        item.CaloriesPerPortion = recipe.NutritionPerPortion.Calories;
        item.ProteinsPerPortion = recipe.NutritionPerPortion.Proteins;
        item.FatsPerPortion = recipe.NutritionPerPortion.Fats;
        item.CarbohydratesPerPortion = recipe.NutritionPerPortion.Carbohydrates;
    }

    public static PlanningIngredient[] Ingredients(MealItem item) =>
        item.PlannedIngredientsJson == null ? [] :
        JsonSerializer.Deserialize<PlanningIngredient[]>(item.PlannedIngredientsJson) ?? [];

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
