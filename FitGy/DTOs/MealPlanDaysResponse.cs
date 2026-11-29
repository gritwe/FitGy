using FitGy.Models.Nutrition;
using FitGy.Services;

namespace FitGy.DTOs;

public record MealPlanDaysResponse(
    int Id, string Goal, DateOnly StartDate, DateOnly EndDate,
    string Status, NutritionValues DailyTarget, IReadOnlyList<MealPlanDayResponse> Days)
{
    public IReadOnlyList<string> BalanceWarnings
    {
        get
        {
            var incomplete = Days.Where(day => day.Nutrition == null).Select(day => day.DayNumber).ToArray();
            var outside = Days.Where(day => day.Nutrition != null && DailyTarget.Calories > 0 &&
                (Math.Abs(day.Nutrition.Calories - DailyTarget.Calories) / DailyTarget.Calories > 0.15m ||
                 DailyTarget.Proteins > 0 && Math.Abs(day.Nutrition.Proteins - DailyTarget.Proteins) / DailyTarget.Proteins > 0.25m ||
                 DailyTarget.Fats > 0 && Math.Abs(day.Nutrition.Fats - DailyTarget.Fats) / DailyTarget.Fats > 0.25m ||
                 DailyTarget.Carbohydrates > 0 && Math.Abs(day.Nutrition.Carbohydrates - DailyTarget.Carbohydrates) / DailyTarget.Carbohydrates > 0.25m))
                .Select(day => day.DayNumber).ToArray();
            var warnings = new List<string>();
            if (incomplete.Length > 0)
                warnings.Add("Не определено КБЖУ для дней: " + string.Join(", ", incomplete));
            if (outside.Length > 0)
                warnings.Add("Доступные блюда не позволили приблизить КБЖУ к цели для дней: " + string.Join(", ", outside));
            return warnings;
        }
    }

    public static MealPlanDaysResponse From(MealPlan plan, IEnumerable<Meal> meals, IEnumerable<MealItemSnapshot> items)
    {
        var byMeal = items.ToLookup(snapshot => snapshot.Item.MealId);
        var days = meals.OrderBy(meal => meal.Date).ThenBy(meal => meal.Time).ThenBy(meal => meal.Id)
            .GroupBy(meal => meal.Date)
            .Select(group =>
            {
                var entries = group.Select(meal =>
                {
                    var dishes = byMeal[meal.Id].OrderBy(snapshot => snapshot.Item.Id).Select(ToDish).ToArray();
                    return new MealPlanMealResponse(meal.Id, meal.MealType, meal.Time, dishes,
                        MealSnapshotService.Sum(dishes.Select(dish => dish.Nutrition)), meal.ConsumptionStatus, meal.MarkedTime);
                }).ToArray();
                return new MealPlanDayResponse(group.Key, group.Key.DayNumber - plan.StartDate.DayNumber + 1,
                    entries, MealSnapshotService.Sum(entries.Select(meal => meal.Nutrition)));
            }).ToArray();

        return new MealPlanDaysResponse(plan.Id, plan.Goal, plan.StartDate, plan.EndDate, plan.Status,
            new NutritionValues(plan.DailyCalories, plan.Proteins, plan.Fats, plan.Carbohydrates), days);
    }

    private static MealPlanDishResponse ToDish(MealItemSnapshot snapshot)
    {
        var item = snapshot.Item;
        var ingredients = snapshot.Ingredients.Count == 0 ? null :
            snapshot.Ingredients.OrderBy(ingredient => ingredient.Position)
                .Select(ingredient =>
                {
                    var grams = ingredient.GramsPerPortion * item.Quantity;
                    var nutrition = ingredient.CaloriesPer100Grams is decimal calories &&
                        ingredient.ProteinsPer100Grams is decimal proteins &&
                        ingredient.FatsPer100Grams is decimal fats &&
                        ingredient.CarbohydratesPer100Grams is decimal carbs
                        ? MealPlanBuilder.Scale(new(calories, proteins, fats, carbs), grams / 100) : null;
                    return new MealPlanIngredientResponse(ingredient.ProductId, ingredient.Name, grams, nutrition);
                })
                .ToArray();
        var isRecipe = item.ReceptId != null;
        return new MealPlanDishResponse(item.Id, item.ReceptId, item.ProductFoodId,
            item.PlannedRecipeName ?? snapshot.CatalogName,
            isRecipe ? item.Quantity : null,
            isRecipe ? item.GramsPerPortion * item.Quantity : item.Quantity,
            MealSnapshotService.Nutrition(item), item.PlannedCookingMethod, ingredients);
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
