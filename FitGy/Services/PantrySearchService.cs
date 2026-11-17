namespace FitGy.Services;

public record PantryMatch(PlanningRecipe Recipe, IReadOnlyList<PlanningIngredient> MissingIngredients,
    decimal CalorieDifference);

public static class PantrySearchService
{
    public static IReadOnlyList<PantryMatch> Search(
        IReadOnlyList<PlanningRecipe> candidates, IReadOnlyDictionary<int, decimal?> pantry,
        int maxMissing, decimal targetCalories)
    {
        return candidates.Select(recipe =>
        {
            var ingredients = recipe.Ingredients.GroupBy(ingredient => ingredient.ProductId)
                .Select(group => new PlanningIngredient(group.Key, group.First().Name,
                    group.Sum(ingredient => ingredient.GramsPerPortion)));
            var missing = ingredients.Select(ingredient =>
            {
                var available = pantry.GetValueOrDefault(ingredient.ProductId);
                var needed = !pantry.ContainsKey(ingredient.ProductId) ? ingredient.GramsPerPortion :
                    available.HasValue ? Math.Max(0, ingredient.GramsPerPortion - available.Value) : 0;
                return ingredient with { GramsPerPortion = needed };
            }).Where(ingredient => ingredient.GramsPerPortion > 0).ToArray();
            return new PantryMatch(recipe, missing, Math.Abs(recipe.NutritionPerPortion.Calories - targetCalories));
        }).Where(match => match.MissingIngredients.Count <= maxMissing)
            .OrderBy(match => match.MissingIngredients.Count)
            .ThenBy(match => match.CalorieDifference).ThenBy(match => match.Recipe.RecipeId)
            .Take(100).ToArray();
    }
}
