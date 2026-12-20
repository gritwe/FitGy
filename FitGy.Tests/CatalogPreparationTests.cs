using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using NUnit.Framework;

namespace FitGy.Tests;

public class CatalogPreparationTests
{
    private static RecipeComposition Recipe() => new(
        new Recept { Id = 1, Name = "Рис с овощами", SourceCategory = "garnish" },
        [new(new RecipeIngredient { ProductFoodId = 7, Quantity = 700, Unit = "г" },
            new ProductFood { Name = "Рис", Calories = 100, Proteins = 2, Fats = 1, Carbohydrates = 20 })]);

    private static RecipeNutritionResult Result() => new(1, null, "Complete",
        new(700, 14, 7, 140), null, new(100, 2, 1, 20), 1, 1, [])
        { IngredientWeightsInOrder = [700] };

    [Test]
    [Category("Defense")]
    public void ImportedRecipeUsesExplicitlyEstimatedMassAndScaledNutrition()
    {
        var candidate = RecipePlanningService.Prepare(Recipe(), Result(), new NutritionSettings())!;
        Assert.That(candidate.PortionGrams, Is.EqualTo(350));
        Assert.That(candidate.NutritionPerPortion.Calories, Is.EqualTo(350));
        Assert.That(candidate.Ingredients.Single().GramsPerPortion, Is.EqualTo(350));
        Assert.That(candidate.Evidence, Does.Contain("не подтверждены"));
    }

    [Test]
    [Category("Defense")]
    public void ExcludedProductsAndPartialNutritionBlockImportedRecipes()
    {
        Assert.That(RecipePlanningService.Prepare(Recipe(), Result(), new() { ExcludedProductIds = [7] }), Is.Null);
        Assert.That(RecipePlanningService.Prepare(Recipe(), Result() with { Status = "Partial" }, new()), Is.Null);
    }

    [Test]
    public void SaucesAreProcessedButAreNotStandaloneMeals()
    {
        var recipe = Recipe();
        recipe.Recipe.SourceCategory = "sauces";
        Assert.That(RecipePlanningService.Prepare(recipe, Result(), new()), Is.Null);
    }
}
