using FitGy.Models;
using FitGy.Services;
using Microsoft.EntityFrameworkCore;
using FitGy.Models.Nutrition;

namespace FitGy.Data;

public class StarterPlanningRecipes(FitGyDbContext context, RecipeNutritionService nutrition)
{
    private const string Prefix = "fitgy:starter:v1/";
    private const string Evidence = "FitGy, рецептура v1. Одна порция состоит из указанных навесок готовых к употреблению компонентов. Выход задан суммой навесок, нагрев и слив после взвешивания не предусмотрены. КБЖУ рассчитано из карточек продуктов на 100 г.";

    private record Dish(string Key, string Name, string MealType, string[] Allergens,
        (string Name, int Grams)[] Ingredients);

    private static readonly Dish[] Dishes =
    [
        new("cottage-cheese-banana", "Творог с бананом и черникой", "breakfast", ["молоко"],
            [("Творог 5%", 180), ("Банан", 120), ("Черника", 60)]),
        new("cottage-cheese-pear", "Творог с грушей и малиной", "breakfast", ["молоко"],
            [("Творог 2%", 200), ("Груша", 160), ("Малина", 70)]),
        new("chicken-chickpea", "Боул с курицей, нутом и огурцом", "lunch", [],
            [("Куриная грудка вареная", 160), ("Нут вареный", 180), ("Огурец", 100), ("Масло оливковое", 12)]),
        new("tuna-avocado", "Салат с тунцом, авокадо и нутом", "lunch", ["рыба"],
            [("Тунец в собственном соку", 150), ("Авокадо", 100), ("Нут вареный", 130), ("Огурец", 100)]),
        new("chicken-avocado", "Салат с курицей, авокадо и морковью", "dinner", [],
            [("Куриная грудка вареная", 150), ("Авокадо", 110), ("Морковь", 100), ("Огурец", 100)]),
        new("chickpea-feta", "Салат с нутом, фетой и морковью", "dinner", ["молоко"],
            [("Нут вареный", 220), ("Сыр Фета", 60), ("Морковь", 110), ("Масло оливковое", 8)]),
        new("kefir-strawberries", "Кефир с клубникой и бананом", "snack", ["молоко"],
            [("Кефир 1%", 180), ("Клубника", 100), ("Банан", 70)]),
        new("fruit-bowl", "Фруктовая тарелка с черникой", "snack", [],
            [("Яблоко", 120), ("Груша", 100), ("Черника", 50)])
    ];

    public async Task<int> AddAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(180942311, 1)", cancellationToken);

        var existing = await context.Recepts.AsNoTracking()
            .Where(recipe => recipe.SourceLink != null && recipe.SourceLink.StartsWith(Prefix))
            .Select(recipe => recipe.SourceLink!)
            .ToListAsync(cancellationToken);
        var missing = Dishes.Where(dish => !existing.Contains(Prefix + dish.Key)).ToArray();

        var productNames = missing.SelectMany(dish => dish.Ingredients)
            .Select(ingredient => ingredient.Name).Distinct().ToArray();
        var products = await context.ProductFoods
            .Where(product => productNames.Contains(product.Name))
            .ToListAsync(cancellationToken);
        foreach (var name in productNames)
        {
            if (products.Count(product => product.Name == name) != 1)
                throw new InvalidOperationException($"Ожидалась одна карточка продукта «{name}».");
        }
        var byName = products.ToDictionary(product => product.Name, StringComparer.Ordinal);

        foreach (var dish in missing)
        {
            var recipe = new Recept
            {
                SourceLink = Prefix + dish.Key,
                SourceCategory = "fitgy-starter",
                Name = dish.Name,
                Description = "Одна порция из взвешенных готовых компонентов.",
                CookingMethod = "Подготовьте компоненты: фрукты и овощи вымойте и очистите при необходимости. Курицу и нут используйте отварными, тунец взвесьте после слива жидкости. Взвесьте съедобные части и выложите в одну тарелку. После взвешивания не нагревайте и не сливайте жидкость.",
                CookingTimeMinutes = 10,
                Servings = 1,
                Ingredients = dish.Ingredients.Select((ingredient, index) => new RecipeIngredient
                {
                    OriginalName = ingredient.Name,
                    Quantity = ingredient.Grams,
                    Unit = "г",
                    ProductFood = byName[ingredient.Name],
                    ProductFoodId = byName[ingredient.Name].Id,
                    SortOrder = index + 1
                }).ToList()
            };
            var values = await nutrition.CalculateAsync(recipe, cancellationToken);
            if (!RecipePlanningService.CanReview(values))
                throw new InvalidOperationException($"Не удалось рассчитать рецепт «{dish.Name}».");

            recipe.Calories = values.CalculatedTotal.Calories;
            recipe.Proteins = values.CalculatedTotal.Proteins;
            recipe.Fats = values.CalculatedTotal.Fats;
            recipe.Carbohydrates = values.CalculatedTotal.Carbohydrates;

            context.RecipePlanningReviews.Add(new RecipePlanningReview
            {
                Recept = recipe,
                MealTypes = [dish.MealType],
                PresentAllergens = dish.Allergens,
                CookedYieldGrams = dish.Ingredients.Sum(ingredient => ingredient.Grams),
                Evidence = Evidence,
                Fingerprint = RecipePlanningService.Fingerprint(recipe, values),
                ReviewedAtUtc = DateTime.UtcNow,
                ReviewedBy = "fitgy-starter-v1"
            });
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return missing.Length;
    }
}
