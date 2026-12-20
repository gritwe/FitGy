using FitGy.DTOs;
using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using NUnit.Framework;

namespace FitGy.Tests;

public class MealPlanGenerationTests
{
    private static readonly DateOnly Start = new(2026, 11, 17);
    private static readonly string[] MealTypes = ["breakfast", "lunch", "snack", "dinner"];

    [TestCase(7, 4)]
    [TestCase(14, 4)]
    [TestCase(28, 4)]
    [TestCase(7, 3)]
    public void BuildsAllDatesAndRequestedMeals(int duration, int mealsPerDay)
    {
        var result = new MealPlanBuilder().Build(Candidates(), Settings(), Start, duration, mealsPerDay);
        var days = result.Selections.GroupBy(selection => selection.Date).ToArray();
        var expected = mealsPerDay == 4 ? MealTypes : MealTypes.Where(type => type != "snack").ToArray();

        Assert.That(result.MissingMealTypes, Is.Empty);
        Assert.That(days.Select(day => day.Key), Is.EqualTo(Enumerable.Range(0, duration).Select(Start.AddDays)));
        foreach (var day in days)
        {
            Assert.That(day.Select(meal => meal.Type), Is.EqualTo(expected));
            Assert.That(day.All(meal => meal.Recipe.MealTypes.Contains(meal.Type)), Is.True);
            Assert.That(day.All(meal => meal.Portions is >= 0.5m and <= 2m), Is.True);
        }
    }

    [Test]
    [Category("Defense")]
    public void MissingMealTypeReturnsNoPartialPlan()
    {
        var onlyBreakfast = Candidates().Where(recipe => recipe.MealTypes.Contains("breakfast")).ToArray();
        var result = new MealPlanBuilder().Build(onlyBreakfast, Settings(), Start, 7, 4);

        Assert.That(result.MissingMealTypes, Is.EqualTo(new[] { "lunch", "snack", "dinner" }));
        Assert.That(result.Selections, Is.Empty);
    }

    [Test]
    [Category("Defense")]
    public void PreferencesBreakTiesAndVarietyUsesAlternatives()
    {
        var settings = Settings();
        settings.PreferredProductIds = [7];
        var candidates = Candidates();
        var result = new MealPlanBuilder().Build(candidates, settings, Start, 7, 4);
        var breakfasts = result.Selections.Where(meal => meal.Type == "breakfast").ToArray();

        Assert.That(breakfasts[0].Recipe.RecipeId, Is.EqualTo(2));
        Assert.That(breakfasts.Select(meal => meal.Recipe.RecipeId).Distinct(), Has.Exactly(2).Items);
    }

    [Test]
    [Category("Defense")]
    public void MatchingPortionTargetsProduceMatchingDailyNutrition()
    {
        var settings = Settings();
        var result = new MealPlanBuilder().Build(Candidates(), settings, Start, 7, 4);

        foreach (var day in result.Selections.GroupBy(selection => selection.Date))
        {
            Assert.That(day.Sum(meal => meal.Recipe.NutritionPerPortion.Calories * meal.Portions), Is.EqualTo(2000m));
            Assert.That(day.Sum(meal => meal.Recipe.NutritionPerPortion.Proteins * meal.Portions), Is.EqualTo(100m));
        }
    }

    [Test]
    [Category("Defense")]
    public void ViewScalesSavedRecipeAndAddsMealAndDayTotals()
    {
        var plan = new MealPlan { StartDate = Start, DailyCalories = 2000, Proteins = 100 };
        var meals = new[]
        {
            new Meal { Id = 3, Date = Start, MealType = "lunch", Time = new TimeOnly(13, 0) },
            new Meal { Id = 2, Date = Start, MealType = "breakfast", Time = new TimeOnly(8, 0) }
        };
        var item = new MealItem
        {
            Id = 1, MealId = 2, ReceptId = 10, Quantity = 1.5m,
            PlannedRecipeName = "Сохранённое название", PlannedCookingMethod = "Смешать",
            GramsPerPortion = 140m, CaloriesPerPortion = 110m, ProteinsPerPortion = 8m,
            FatsPerPortion = 4m, CarbohydratesPerPortion = 12m
        };
        var second = new MealItem
        {
            Id = 2, MealId = 3, Quantity = 1m, ReceptId = 18, GramsPerPortion = 300m,
            CaloriesPerPortion = 300m, ProteinsPerPortion = 15m, FatsPerPortion = 7m, CarbohydratesPerPortion = 41m
        };

        var snapshot = MealSnapshotService.CreateSnapshot(item, [new(7, "Яблоко", 140m)]);
        var response = MealPlanResponseService.From(plan, meals, [snapshot, new(second, [])]);
        var day = response.Days.Single();
        var dish = day.Meals[0].Dishes.Single();

        Assert.Multiple(() =>
        {
            Assert.That(response.DailyTarget.Calories, Is.EqualTo(2000m));
            Assert.That(day.DayNumber, Is.EqualTo(1));
            Assert.That(dish.Name, Is.EqualTo("Сохранённое название"));
            Assert.That(dish.Grams, Is.EqualTo(210m));
            Assert.That(dish.Ingredients!.Single().Grams, Is.EqualTo(210m));
            Assert.That(day.Meals[0].Nutrition, Is.EqualTo(new NutritionValues(165m, 12m, 6m, 18m)));
            Assert.That(day.Nutrition, Is.EqualTo(new NutritionValues(465m, 27m, 13m, 59m)));
        });
    }

    [Test]
    public void LegacyItemWithUnknownNutritionDoesNotProduceMisleadingZeroTotal()
    {
        var plan = new MealPlan { StartDate = Start };
        var meal = new Meal { Id = 1, Date = Start };
        var response = MealPlanResponseService.From(plan, [meal], [new(new MealItem { MealId = 1, ReceptId = 7 }, [])]);

        Assert.That(response.Days.Single().Nutrition, Is.Null);
    }

    private static PlanningRecipe[] Candidates()
    {
        decimal[] shares = [0.27m, 0.34m, 0.12m, 0.27m];
        return MealTypes.SelectMany((type, index) =>
        {
            var target = new NutritionValues(2000, 100, 70, 220);
            var value = MealPlanBuilder.Scale(target, shares[index]);
            return new[]
            {
                new PlanningRecipe(index * 2 + 1, "Первое блюдо", [type], 350, value, "test"),
                new PlanningRecipe(index * 2 + 2, "Второе блюдо", [type], 350, value, "test")
                {
                    Ingredients = [new PlanningIngredient(7, "Яблоко", 100m)]
                }
            };
        }).ToArray();
    }

    private static NutritionSettings Settings() => new()
    {
        DailyCalories = 2000, Proteins = 100, Fats = 70, Carbohydrates = 220
    };
}
