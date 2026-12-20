using FitGy.Services;
using NUnit.Framework;
using FitGy.Models.Nutrition;

namespace FitGy.Tests;

public class RecipePlanningTests
{
    [Test]
    [Category("Defense")]
    public void ExclusionsAndUnknownProductsAreChecked()
    {
        Assert.That(RecipePlanningService.Allows(Recipe(), new NutritionSettings { ExcludedProductIds = [7] }), Is.False);

        var recipe = Recipe();
        recipe.Ingredients.Single().Row.ProductFoodId = null;
        Assert.That(RecipePlanningService.Allows(recipe, new NutritionSettings()), Is.False);
    }

    private static RecipeComposition Recipe() => new(
        new Recept { Servings = 2 },
        [new(new RecipeIngredient { Name = "Продукт", ProductFoodId = 7, Quantity = 150, Unit = "г" },
            new ProductFood { Id = 7, Name = "Продукт", Calories = 120 })]);
}
