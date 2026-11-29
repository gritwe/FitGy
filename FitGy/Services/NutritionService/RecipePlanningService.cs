using FitGy.Data;
using FitGy.Models.Nutrition;
using Microsoft.EntityFrameworkCore;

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
        var recipes = await context.Recepts.AsNoTracking().OrderBy(recipe => recipe.Id).ToListAsync(cancellationToken);
        var ingredients = await nutrition.LoadIngredientsAsync(recipes.Select(recipe => recipe.Id).ToArray(), cancellationToken);
        var candidates = new List<PlanningRecipe>();
        foreach (var recipe in recipes)
        {
            var composition = new RecipeComposition(recipe, ingredients[recipe.Id].ToArray());
            var result = await nutrition.CalculateAsync(composition, cancellationToken);
            var candidate = Prepare(composition, result, settings);
            if (candidate != null)
                candidates.Add(candidate);
        }
        var tea = await LoadTeaAsync(settings, cancellationToken);
        if (tea != null)
            candidates.Add(tea);
        return candidates;
    }

    public async Task<PlanningRecipe?> GetCandidateAsync(int id, NutritionSettings settings, CancellationToken ct)
    {
        if (id < 0)
        {
            var tea = await LoadTeaAsync(settings, ct);
            return tea?.RecipeId == id ? tea : null;
        }

        var composition = await nutrition.LoadAsync(id, ct);
        if (composition == null || !Allows(composition, settings))
            return null;

        return Prepare(composition, await nutrition.CalculateAsync(composition, ct), settings);
    }

    private async Task<PlanningRecipe?> LoadTeaAsync(NutritionSettings settings, CancellationToken ct)
    {
        var tea = await context.ProductFoods.AsNoTracking().SingleOrDefaultAsync(product =>
            product.Name == "Чай чёрный заваренный без добавок", ct);
        if (tea == null || settings.ExcludedProductIds.Contains(tea.Id))
            return null;
        var values = new NutritionValues(tea.Calories, tea.Proteins, tea.Fats, tea.Carbohydrates);
        return new PlanningRecipe(-tea.Id, tea.Name, ["breakfast", "lunch", "dinner", "snack"],
            250, MealPlanBuilder.Scale(values, 2.5m), "Карточка готового напитка на 100 г")
        {
            MealRole = "drink", Kind = "drink", ProductId = tea.Id,
            CookingMethod = "Заварите чай без сахара и молока. Количество указано для готового напитка.",
            Ingredients = [new PlanningIngredient(tea.Id, tea.Name, 250, values)]
        };
    }

    public static PlanningRecipe? Prepare(RecipeComposition composition, RecipeNutritionResult result, NutritionSettings settings)
    {
        var recipe = composition.Recipe;
        var kind = DishClassification.Kind(recipe.Name, recipe.SourceCategory);
        var types = DishClassification.MealTypes(kind);
        var ingredients = composition.Ingredients;
        if (types.Length == 0 || result.Status != "Complete" || result.CalculatedTotal.Calories <= 0 ||
            !Allows(composition, settings) || ingredients.Any(i => i.Product == null) ||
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
