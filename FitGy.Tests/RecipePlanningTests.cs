using RangeAttribute = System.ComponentModel.DataAnnotations.RangeAttribute;
using FitGy.Services;
using NUnit.Framework;
using FitGy.Models.Nutrition;
using FitGy.Controllers;

namespace FitGy.Tests;

public class RecipePlanningTests
{
    [Test]
    public void ExclusionsAndUnknownProductsAreChecked()
    {
        Assert.That(RecipePlanningService.Allows(Recipe(), new NutritionSettings { ExcludedProductIds = [7] }), Is.False);

        var recipe = Recipe();
        recipe.Ingredients.Single().Row.ProductFoodId = null;
        Assert.That(RecipePlanningService.Allows(recipe, new NutritionSettings()), Is.False);
    }

    [TestCase("Partial", 2, false)]
    [TestCase("Complete", null, false)]
    [TestCase("Complete", 2, true)]
    public void ReviewRequiresCompleteNutritionAndKnownServings(
        string status, int? servings, bool expected)
    {
        Assert.That(RecipePlanningService.CanReview(Result(status, servings)), Is.EqualTo(expected));
    }

    [Test]
    public void ReviewBecomesStaleWhenRecipeCompositionChanges()
    {
        var recipe = Recipe();
        var original = RecipePlanningService.Fingerprint(recipe, Result());
        recipe.Ingredients.Single().Row.Quantity = 25;
        Assert.That(RecipePlanningService.Fingerprint(recipe, Result()), Is.Not.EqualTo(original));
    }

    [Test]
    public void ReviewBecomesStaleWhenProductNutritionOrConversionChanges()
    {
        var recipe = Recipe();
        var original = RecipePlanningService.Fingerprint(recipe, Result());
        var changedWeight = Result() with { IngredientWeightsInOrder = [170] };
        Assert.That(RecipePlanningService.Fingerprint(recipe, changedWeight), Is.Not.EqualTo(original));

        recipe.Ingredients.Single().Product!.Calories = 180;
        Assert.That(RecipePlanningService.Fingerprint(recipe, Result()), Is.Not.EqualTo(original));
    }

    [Test]
    [SetCulture("ru-RU")]
    public void YieldValidationSupportsRussianCulture()
    {
        var range = typeof(RecipePlanningController.ReviewRequest).GetConstructors().Single()
            .GetParameters().Single(parameter => parameter.Name == "CookedYieldGrams")
            .GetCustomAttributes(typeof(RangeAttribute), inherit: false).Cast<RangeAttribute>().Single();

        Assert.That(range.IsValid(360.5m), Is.True);
        Assert.That(range.IsValid(0m), Is.False);
    }

    private static RecipeNutritionResult Result(string status = "Complete", int? servings = 2)
    {
        var values = new NutritionValues(100, 10, 5, 5);
        return new RecipeNutritionResult(1, servings, status, values, values, values, 1, 1, [])
        {
            IngredientWeightsInOrder = [150]
        };
    }

    private static RecipeComposition Recipe() => new(
        new Recept { Servings = 2 },
        [new(new RecipeIngredient { Name = "Продукт", ProductFoodId = 7, Quantity = 150, Unit = "г" },
            new ProductFood { Id = 7, Name = "Продукт", Calories = 120 })]);
}
