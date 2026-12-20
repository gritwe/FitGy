using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using FitGy.DTOs;
using NUnit.Framework;

namespace FitGy.Tests;

public class CompositeMealTests
{
    private static PlanningRecipe Dish(int id, string role, decimal calories) =>
        new(id, role, ["breakfast", "lunch", "snack", "dinner"], 250,
            new(calories, calories / 10, calories / 20, calories / 8), "test") { MealRole = role };

    [Test]
    [Category("Defense")]
    public void EachMealHasMainSideAndDrinkAndCountsTheirCombinedNutrition()
    {
        var candidates = new[] { Dish(1, "main", 400), Dish(2, "side", 100), Dish(3, "drink", 2) };
        var result = new MealPlanBuilder().Build(candidates,
            new NutritionSettings { DailyCalories = 3000, Proteins = 180, Fats = 90, Carbohydrates = 340 },
            new(2026, 11, 17), 7, 4);
        var meals = result.Selections.GroupBy(selection => new { selection.Date, selection.Type }).ToArray();
        Assert.That(meals, Has.Length.EqualTo(28));
        foreach (var meal in meals)
        {
            Assert.That(meal.Select(s => s.Recipe.MealRole), Is.EquivalentTo(new[] { "main", "side", "drink" }));
            Assert.That(meal.Count(s => s.Recipe.MealRole == "drink"), Is.EqualTo(1));
        }
    }

    [Test]
    public void DrinksCannotBecomeTheOnlyFoodInAMeal()
    {
        var result = new MealPlanBuilder().Build([Dish(3, "drink", 2)],
            new NutritionSettings { DailyCalories = 2000 }, new(2026, 11, 17), 7, 4);
        Assert.That(result.Selections, Is.Empty);
        Assert.That(result.MissingMealTypes.Count, Is.EqualTo(4));
    }

    [Test]
    [Category("Defense")]
    public void ProductDrinkSavesCorrectGramsNutritionAndShopping()
    {
        var tea = Dish(-7, "drink", 2.5m) with
        {
            ProductId = 7,
            Ingredients = [new PlanningIngredient(7, "Чай", 250, new(1, 0, 0, 0.3m))]
        };
        var item = new MealItem();
        var snapshot = MealSnapshotService.Apply(item, tea, 1);
        Assert.That(item.ReceptId, Is.Null);
        Assert.That(item.ProductFoodId, Is.EqualTo(7));
        Assert.That(item.Quantity, Is.EqualTo(250));
        Assert.That(MealSnapshotService.Nutrition(item)!.Calories, Is.EqualTo(2.5m));
        Assert.That(NutritionReportService.Shopping([snapshot]).Products.Single().Grams, Is.EqualTo(250));
    }
}
