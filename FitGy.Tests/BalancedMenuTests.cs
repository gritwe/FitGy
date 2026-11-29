using FitGy.Data;
using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace FitGy.Tests;

public class BalancedMenuTests
{
    [TestCase("Салат с блинами Гурман", "salads", "salad")]
    [TestCase("Салат с омлетом", "salads", "salad")]
    [TestCase("Блинный торт", "cakes", "dessert")]
    [TestCase("Овсяная каша с сыром", "garnish", "porridge")]
    [TestCase("Каша с грибами", "garnish", "hot")]
    [TestCase("Омлет с овощами", "garnish", "eggs")]
    public void RecognizesDishesByCategoryAndMeaningfulTitle(string name, string category, string expected)
    {
        Assert.That(DishClassification.Kind(name, category), Is.EqualTo(expected));
    }

    [Test]
    public void InfeasibleNutritionIsVisibleInThePlanResponse()
    {
        var plan = new MealPlan { StartDate = new(2026, 11, 17), DailyCalories = 2000, Proteins = 100, Fats = 60, Carbohydrates = 250 };
        var response = MealPlanResponseService.From(plan,
            [new Meal { Id = 1, Date = plan.StartDate }],
            [new(new MealItem { MealId = 1, Quantity = 1, CaloriesPerPortion = 500,
                ProteinsPerPortion = 20, FatsPerPortion = 10, CarbohydratesPerPortion = 50 }, [])]);
        Assert.That(response.BalanceWarnings.Count, Is.EqualTo(1));
    }

    [TestCase(1600, 4)]
    [TestCase(2168, 4)]
    [TestCase(3000, 3)]
    public async Task RealCatalogProducesVariedTwentyEightDayMenu(int calories, int mealsPerDay)
    {
        var connection = Environment.GetEnvironmentVariable("FITGY_CATALOG_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
        {
            Assert.Ignore("Для проверки реального каталога нужна FITGY_CATALOG_TEST_CONNECTION.");
            return;
        }
        await using var context = new FitGyDbContext(new DbContextOptionsBuilder<FitGyDbContext>().UseNpgsql(connection).Options);
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY");
        var service = new RecipePlanningService(context, new RecipeNutritionService(context, new IngredientWeightService(context)));
        var settings = new NutritionSettings { DailyCalories = calories,
            Proteins = Math.Round(calories * 0.25m / 4), Fats = Math.Round(calories * 0.30m / 9),
            Carbohydrates = Math.Round(calories * 0.45m / 4) };
        var candidates = await service.GetCandidatesAsync(settings);
        foreach (var candidate in candidates.GroupBy(recipe => recipe.RecipeId < 0).Select(group => group.First()))
        {
            var single = await service.GetCandidateAsync(candidate.RecipeId, settings, default);
            Assert.That(single, Is.Not.Null);
            Assert.That(single!.NutritionPerPortion, Is.EqualTo(candidate.NutritionPerPortion));
            Assert.That(single.Ingredients, Is.EqualTo(candidate.Ingredients));

            var excluded = new NutritionSettings { ExcludedProductIds = [candidate.Ingredients.First().ProductId] };
            Assert.That(await service.GetCandidateAsync(candidate.RecipeId, excluded, default), Is.Null);
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = new MealPlanBuilder().Build(candidates, settings, new(2026, 11, 17), 28, mealsPerDay);
        var breakfasts = result.Selections.Where(s => s.Type == "breakfast" && s.Recipe.MealRole != "drink").ToArray();
        var lunches = result.Selections.Where(s => s.Type == "lunch").GroupBy(s => s.Date).ToArray();
        var totals = result.Selections.GroupBy(s => s.Date).Select(day => new
        {
            day.Key,
            Calories = day.Sum(s => s.Recipe.NutritionPerPortion.Calories * s.Portions),
            Proteins = day.Sum(s => s.Recipe.NutritionPerPortion.Proteins * s.Portions),
            Fats = day.Sum(s => s.Recipe.NutritionPerPortion.Fats * s.Portions),
            Carbs = day.Sum(s => s.Recipe.NutritionPerPortion.Carbohydrates * s.Portions)
        }).ToArray();
        TestContext.Out.WriteLine($"Candidates={candidates.Count}, generation={watch.ElapsedMilliseconds}ms");
        TestContext.Out.WriteLine($"Porridge={breakfasts.Count(s => s.Recipe.Kind == "porridge")}, unique breakfasts={breakfasts.Select(s => s.Recipe.RecipeId).Distinct().Count()}");
        foreach (var day in totals)
            TestContext.Out.WriteLine($"{day.Key}: {day.Calories:F0} kcal; P={day.Proteins:F0}; F={day.Fats:F0}; C={day.Carbs:F0}");
        Assert.Multiple(() =>
        {
            Assert.That(result.MissingMealTypes, Is.Empty);
            Assert.That(breakfasts.Any(s => s.Recipe.Kind == "salad"), Is.False);
            Assert.That(breakfasts.Count(s => s.Recipe.Kind == "porridge"), Is.GreaterThanOrEqualTo(10));
            Assert.That(breakfasts.Select(s => s.Recipe.RecipeId).Distinct().Count(), Is.GreaterThanOrEqualTo(20));
            Assert.That(breakfasts.GroupBy(s => s.Recipe.RecipeId).Max(group => group.Count()), Is.LessThanOrEqualTo(8));
            Assert.That(lunches, Has.Length.EqualTo(28));
            Assert.That(lunches.All(meal => meal.Any(s => s.Recipe.Kind == "soup") &&
                meal.Any(s => s.Recipe.Kind == "hot") && meal.Any(s => s.Recipe.Kind == "salad")), Is.True);
            Assert.That(totals.All(day => Math.Abs(day.Calories - settings.DailyCalories) / settings.DailyCalories <= 0.15m), Is.True);
        });
    }
}
