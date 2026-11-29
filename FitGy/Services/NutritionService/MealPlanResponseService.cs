using FitGy.DTOs;
using FitGy.Models.Nutrition;

namespace FitGy.Services;

public static class MealPlanResponseService
{
    public static MealPlanDaysResponse From(
        MealPlan plan,
        IEnumerable<Meal> meals,
        IEnumerable<MealItemSnapshot> items)
    {
        var days = new List<MealPlanDayResponse>();
        var byMeal = items.ToLookup(x => x.Item.MealId);

        var groups = meals
            .OrderBy(m => m.Date)
            .ThenBy(m => m.Time)
            .ThenBy(m => m.Id)
            .GroupBy(m => m.Date);

        foreach (var group in groups)
        {
            var entries = new List<MealPlanMealResponse>();

            foreach (var meal in group)
            {
                var dishes = new List<MealPlanDishResponse>();

                foreach (var snapshot in byMeal[meal.Id]
                    .OrderBy(x => x.Item.Id))
                {
                    dishes.Add(ToDish(snapshot));
                }

                entries.Add(new MealPlanMealResponse
                {
                    Id = meal.Id,
                    MealType = meal.MealType,
                    Time = meal.Time,
                    Dishes = dishes,
                    Nutrition = MealSnapshotService.Sum(
                        dishes.Select(d => d.Nutrition)),
                    ConsumptionStatus = meal.ConsumptionStatus,
                    MarkedTime = meal.MarkedTime
                });
            }

            days.Add(new MealPlanDayResponse
            {
                Date = group.Key,
                DayNumber = group.Key.DayNumber
                    - plan.StartDate.DayNumber + 1,
                Meals = entries,
                Nutrition = MealSnapshotService.Sum(
                    entries.Select(m => m.Nutrition))
            });
        }

        var response = new MealPlanDaysResponse
        {
            Id = plan.Id,
            Goal = plan.Goal,
            StartDate = plan.StartDate,
            EndDate = plan.EndDate,
            Status = plan.Status,
            DailyTarget = new NutritionValues(
                plan.DailyCalories,
                plan.Proteins,
                plan.Fats,
                plan.Carbohydrates),
            Days = days
        };

        response.BalanceWarnings = GetBalanceWarnings(response);

        return response;
    }

    private static MealPlanDishResponse ToDish(
        MealItemSnapshot snapshot)
    {
        var item = snapshot.Item;
        var ingredients = new List<MealPlanIngredientResponse>();

        foreach (var ingredient in snapshot.Ingredients
            .OrderBy(i => i.Position))
        {
            var grams = ingredient.GramsPerPortion * item.Quantity;

            NutritionValues? nutrition = null;

            if (ingredient.CaloriesPer100Grams.HasValue &&
                ingredient.ProteinsPer100Grams.HasValue &&
                ingredient.FatsPer100Grams.HasValue &&
                ingredient.CarbohydratesPer100Grams.HasValue)
            {
                var values = new NutritionValues(
                    ingredient.CaloriesPer100Grams.Value,
                    ingredient.ProteinsPer100Grams.Value,
                    ingredient.FatsPer100Grams.Value,
                    ingredient.CarbohydratesPer100Grams.Value);

                nutrition = MealPlanBuilder.Scale(values, grams / 100m);
            }

            ingredients.Add(new MealPlanIngredientResponse
            {
                ProductId = ingredient.ProductId,
                Name = ingredient.Name,
                Grams = grams,
                Nutrition = nutrition
            });
        }

        var response = new MealPlanDishResponse
        {
            Id = item.Id,
            RecipeId = item.ReceptId,
            ProductId = item.ProductFoodId,
            Name = item.PlannedRecipeName ?? snapshot.CatalogName,
            Nutrition = MealSnapshotService.Nutrition(item),
            CookingMethod = item.PlannedCookingMethod,
            Ingredients = ingredients.Count == 0 ? null : ingredients
        };

        if (item.ReceptId != null)
        {
            response.Portions = item.Quantity;
            response.Grams = item.GramsPerPortion * item.Quantity;
        }
        else
        {
            response.Grams = item.Quantity;
        }

        return response;
    }

    private static IReadOnlyList<string> GetBalanceWarnings(
        MealPlanDaysResponse response)
    {
        var warnings = new List<string>();
        var target = response.DailyTarget;

        foreach (var day in response.Days)
        {
            if (day.Nutrition == null)
            {
                warnings.Add(
                    $"Не определено КБЖУ для дня {day.DayNumber}");
                continue;
            }

            if (target.Calories <= 0)
                continue;

            var actual = day.Nutrition;

            if (IsOutside(actual.Calories, target.Calories, 0.15m) ||
                IsOutside(actual.Proteins, target.Proteins, 0.25m) ||
                IsOutside(actual.Fats, target.Fats, 0.25m) ||
                IsOutside(actual.Carbohydrates, target.Carbohydrates, 0.25m))
            {
                warnings.Add(
                    $"КБЖУ дня {day.DayNumber} отклоняется от нормы");
            }
        }

        return warnings;
    }

    private static bool IsOutside(
        decimal actual, decimal target, decimal limit)
    {
        if (target <= 0)
            return false;

        return Math.Abs(actual - target) / target > limit;
    }
}