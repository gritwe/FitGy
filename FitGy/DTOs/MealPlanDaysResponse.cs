using FitGy.Models;
using FitGy.Services;
using System.Text.Json;

namespace FitGy.DTOs;

public record MealPlanDaysResponse(
    int Id, string Goal, DateOnly StartDate, DateOnly EndDate,
    string Status, NutritionValues DailyTarget, IReadOnlyList<MealPlanDayResponse> Days)
{
    public static MealPlanDaysResponse From(MealPlan plan, IEnumerable<Meal> meals, IEnumerable<MealItem> items)
    {
        var byMeal = items.ToLookup(item => item.MealId);
        var days = meals.OrderBy(meal => meal.Date).ThenBy(meal => meal.Time).ThenBy(meal => meal.Id)
            .GroupBy(meal => meal.Date)
            .Select(group =>
            {
                var entries = group.Select(meal =>
                {
                    var dishes = byMeal[meal.Id].OrderBy(item => item.Id).Select(ToDish).ToArray();
                    return new MealPlanMealResponse(meal.Id, meal.MealType, meal.Time, dishes,
                        Total(dishes.Select(dish => dish.Nutrition)), meal.ConsumptionStatus, meal.MarkedAtUtc);
                }).ToArray();
                return new MealPlanDayResponse(group.Key, group.Key.DayNumber - plan.StartDate.DayNumber + 1,
                    entries, Total(entries.Select(meal => meal.Nutrition)));
            }).ToArray();

        return new MealPlanDaysResponse(plan.Id, plan.Goal, plan.StartDate, plan.EndDate, plan.Status,
            new NutritionValues(plan.DailyCalories, plan.Proteins, plan.Fats, plan.Carbohydrates), days);
    }

    private static MealPlanDishResponse ToDish(MealItem item)
    {
        NutritionValues? value = null;
        if (item.CaloriesPerPortion is decimal calories && item.ProteinsPerPortion is decimal proteins &&
            item.FatsPerPortion is decimal fats && item.CarbohydratesPerPortion is decimal carbohydrates)
        {
            value = MealPlanBuilder.Scale(new NutritionValues(calories, proteins, fats, carbohydrates), item.Quantity);
        }

        var ingredients = item.PlannedIngredientsJson == null ? null :
            JsonSerializer.Deserialize<PlanningIngredient[]>(item.PlannedIngredientsJson)!
                .Select(ingredient => new MealPlanIngredientResponse(
                    ingredient.ProductId, ingredient.Name, ingredient.GramsPerPortion * item.Quantity,
                    ingredient.NutritionPer100Grams == null ? null :
                        MealPlanBuilder.Scale(ingredient.NutritionPer100Grams, ingredient.GramsPerPortion * item.Quantity / 100)))
                .ToArray();
        var isRecipe = item.ReceptId != null;
        return new MealPlanDishResponse(item.Id, item.ReceptId, item.ProductFoodId,
            item.PlannedRecipeName ?? item.Recept?.Name ?? item.ProductFood?.Name,
            isRecipe ? item.Quantity : null,
            isRecipe ? item.GramsPerPortion * item.Quantity : item.Quantity, value, item.PlannedCookingMethod, ingredients);
    }

    private static NutritionValues? Total(IEnumerable<NutritionValues?> values)
    {
        var total = new NutritionValues(0, 0, 0, 0);
        foreach (var value in values)
        {
            if (value == null)
                return null;

            total = new NutritionValues(total.Calories + value.Calories, total.Proteins + value.Proteins,
                total.Fats + value.Fats, total.Carbohydrates + value.Carbohydrates);
        }
        return total;
    }
}

public record MealPlanDayResponse(DateOnly Date, int DayNumber,
    IReadOnlyList<MealPlanMealResponse> Meals, NutritionValues? Nutrition);

public record MealPlanMealResponse(int Id, string MealType, TimeOnly Time,
    IReadOnlyList<MealPlanDishResponse> Dishes, NutritionValues? Nutrition,
    string ConsumptionStatus = "planned", DateTime? MarkedAtUtc = null);

public record MealPlanDishResponse(int Id, int? RecipeId, int? ProductId, string? Name,
    decimal? Portions, decimal? Grams, NutritionValues? Nutrition, string? CookingMethod,
    IReadOnlyList<MealPlanIngredientResponse>? Ingredients);

public record MealPlanIngredientResponse(int ProductId, string Name, decimal Grams, NutritionValues? Nutrition = null);
