using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using NUnit.Framework;

namespace FitGy.Tests;

public class NutritionWorkflowTests
{
    private static MealItemSnapshot Item(int id, decimal portions, params PlanningIngredient[] ingredients)
    {
        var item = new MealItem
        {
            Id = id, MealId = id, ReceptId = 5, Quantity = portions,
            CaloriesPerPortion = 100, ProteinsPerPortion = 10, FatsPerPortion = 4, CarbohydratesPerPortion = 6
        };
        return MealSnapshotService.CreateSnapshot(item, ingredients);
    }

    [Test]
    [Category("Defense")]
    public void ShoppingAggregatesQuantitiesAndIgnoresStatuses()
    {
        var meals = new[]
        {
            new Meal { Id = 1, ConsumptionStatus = "eaten" },
            new Meal { Id = 2, ConsumptionStatus = "skipped" }
        };
        var items = new[] { Item(1, 1.5m, new PlanningIngredient(7, "Яблоко", 100)), Item(2, 2, new PlanningIngredient(7, "Яблоко", 50)) };
        var before = NutritionReportService.Shopping(items);
        var mealItems = items.Select(snapshot => snapshot.Item).ToArray();
        var stats = NutritionReportService.Statistics(meals, mealItems);

        Assert.That(before.Products.Single().Grams, Is.EqualTo(250));
        Assert.That(stats.Eaten, Is.EqualTo(1));
        Assert.That(stats.Skipped, Is.EqualTo(1));
        Assert.That(stats.EatenNutrition!.Calories, Is.EqualTo(150));
        meals[0].ConsumptionStatus = "skipped";
        Assert.That(NutritionReportService.Shopping(items).Products, Is.EqualTo(before.Products));
        Assert.That(NutritionReportService.Statistics(meals, mealItems).EatenNutrition!.Calories, Is.Zero);
    }

    [Test]
    [Category("Defense")]
    public void ReplacementChangesShoppingAndNutritionTogether()
    {
        var item = Item(1, 1, new PlanningIngredient(7, "Яблоко", 150)).Item;
        var recipe = new PlanningRecipe(8, "Новый рецепт", ["breakfast"], 200, new(300, 20, 10, 30), "test")
        { Ingredients = [new(9, "Творог", 200)], CookingMethod = "Смешать" };
        var snapshot = MealSnapshotService.Apply(item, recipe, 2);

        Assert.That(MealSnapshotService.Nutrition(item), Is.EqualTo(new NutritionValues(600, 40, 20, 60)));
        Assert.That(NutritionReportService.Shopping([snapshot]).Products.Single(), Is.EqualTo(new ShoppingProduct(9, "Творог", 400)));
        Assert.That(item.ReceptId, Is.EqualTo(8));
    }

    [Test]
    public void ShoppingMarksUnknownLegacyItemsAndSupportsDirectProducts()
    {
        var unknown = new MealItem { Id = 1, ReceptId = 5, Quantity = 1 };
        var product = new MealItem { Id = 2, ProductFoodId = 7, Quantity = 180 };
        var snapshot = MealSnapshotService.CreateSnapshot(product, [new(7, "Яблоко", 1)]);
        var report = NutritionReportService.Shopping([new(unknown, []), snapshot]);

        Assert.That(report.UnresolvedItemIds, Is.EqualTo(new[] { 1 }));
        Assert.That(report.Products.Single().Grams, Is.EqualTo(180));
    }

    [Test]
    public void DownloadEscapesQuotesAndSpreadsheetFormulas()
    {
        var csv = NutritionReportService.Csv(new ShoppingReport([new(1, "=опасное \"имя\"", 125.5m)], []));
        Assert.That(csv, Does.Contain("\"'=опасное \"\"имя\"\"\";125.5;г"));
    }
}
