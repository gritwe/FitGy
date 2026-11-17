using FitGy.Models;

namespace FitGy.Services;

public static class CatalogPreparation
{
    public static string[] MealTypes(Recept recipe)
    {
        var name = recipe.Name.ToLowerInvariant();
        if (new[] { "каша", "омлет", "сырник", "запеканка", "мюсли", "гранола", "блин", "олад" }.Any(name.Contains))
            return ["breakfast", "snack"];
        return recipe.SourceCategory switch
        {
            "soups" or "garnish" or "salads" => ["lunch", "dinner"],
            "sandwiches" => ["breakfast", "snack"],
            "drinks" => ["breakfast", "lunch", "dinner", "snack"],
            "desserts" or "cakes" or "snacks" => ["snack"],
            _ => []
        };
    }

    public static PlanningRecipe? Prepare(Recept recipe, RecipeNutritionResult result, NutritionSettings settings)
    {
        // Неизвестный аллерген и непроверенное ограничение закрывают допуск.
        if (RecipePlanningService.NormalizeTags(settings.Allergens).Length > 0 ||
            RecipePlanningService.NormalizeTags(settings.Restrictions).Length > 0)
            return null;
        var types = MealTypes(recipe);
        var ingredients = recipe.Ingredients.OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToArray();
        if (types.Length == 0 || result.Status != "Complete" || result.CalculatedTotal.Calories <= 0 ||
            ingredients.Any(i => i.ProductFood == null || !i.ProductFoodId.HasValue ||
                settings.ExcludedProductIds.Contains(i.ProductFoodId.Value)) ||
            result.IngredientWeightsInOrder.Count != ingredients.Length)
            return null;

        var mass = result.IngredientWeightsInOrder.Sum();
        if (mass <= 0)
            return null;
        var portionGrams = types.Contains("lunch") ? 350m : types.Contains("breakfast") ? 250m : 150m;
        var factor = portionGrams / mass;
        const string evidence = "Расчётная порция по массе ингредиентов. Выход после приготовления и число порций источником не подтверждены. Коэффициенты единиц и диапазоны количества могут быть приблизительными.";
        return new PlanningRecipe(recipe.Id, recipe.Name, types, portionGrams,
            MealPlanBuilder.Scale(result.CalculatedTotal, factor), evidence)
        {
            MealRole = recipe.SourceCategory switch
            {
                "drinks" => "drink",
                "salads" => "side",
                "desserts" or "cakes" or "snacks" => types.Contains("breakfast") ? "main" : "side",
                _ => "main"
            },
            CookingMethod = evidence + "\n\n" + recipe.CookingMethod,
            Ingredients = ingredients.Select((ingredient, index) => new PlanningIngredient(
                ingredient.ProductFoodId!.Value, ingredient.ProductFood!.Name,
                result.IngredientWeightsInOrder[index] * factor,
                new NutritionValues(ingredient.ProductFood.Calories, ingredient.ProductFood.Proteins,
                    ingredient.ProductFood.Fats, ingredient.ProductFood.Carbohydrates))).ToArray()
        };
    }
}
