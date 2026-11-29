using FitGy.Models.Nutrition;

namespace FitGy.Services;

public static class CatalogPreparation
{
    public static PlanningRecipe? Prepare(RecipeComposition composition, RecipeNutritionResult result, NutritionSettings settings)
    {
        var recipe = composition.Recipe;
        var kind = DishClassification.Kind(recipe.Name, recipe.SourceCategory);
        var types = DishClassification.MealTypes(kind);
        var ingredients = composition.Ingredients;
        if (types.Length == 0 || result.Status != "Complete" || result.CalculatedTotal.Calories <= 0 ||
            !RecipePlanningService.Allows(composition, settings) || ingredients.Any(i => i.Product == null) ||
            result.IngredientWeightsInOrder.Count != ingredients.Count)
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
            Kind = kind,
            MealRole = DishClassification.Role(kind),
            CookingMethod = evidence + "\n\n" + recipe.CookingMethod,
            Ingredients = ingredients.Select((ingredient, index) => new PlanningIngredient(
                ingredient.Row.ProductFoodId!.Value, ingredient.Product!.Name,
                result.IngredientWeightsInOrder[index] * factor,
                new NutritionValues(ingredient.Product.Calories, ingredient.Product.Proteins,
                    ingredient.Product.Fats, ingredient.Product.Carbohydrates))).ToArray()
        };
    }
}
