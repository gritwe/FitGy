using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using NUnit.Framework;

namespace FitGy.Tests;

public class CatalogPreparationTests
{
    private static Recept Recipe() => new()
    {
        Id = 1, Name = "Рис с овощами", SourceCategory = "garnish",
        Ingredients = [new RecipeIngredient { ProductFoodId = 7, Quantity = 700, Unit = "г",
            ProductFood = new ProductFood { Name = "Рис", Calories = 100, Proteins = 2, Fats = 1, Carbohydrates = 20 } }]
    };
    private static RecipeNutritionResult Result() => new(1, null, "Complete",
        new(700, 14, 7, 140), null, new(100, 2, 1, 20), 1, 1, [], true)
        { IngredientWeightsInOrder = [700] };

    [Test]
    public void ImportedRecipeUsesExplicitlyEstimatedMassAndScaledNutrition()
    {
        var candidate = CatalogPreparation.Prepare(Recipe(), Result(), new NutritionSettings())!;
        Assert.That(candidate.PortionGrams, Is.EqualTo(350));
        Assert.That(candidate.NutritionPerPortion.Calories, Is.EqualTo(350));
        Assert.That(candidate.Ingredients.Single().GramsPerPortion, Is.EqualTo(350));
        Assert.That(candidate.Evidence, Does.Contain("не подтверждены"));
    }

    [Test]
    public void UnknownAllergensRestrictionsAndExcludedProductsBlockImportedRecipes()
    {
        Assert.That(CatalogPreparation.Prepare(Recipe(), Result(), new() { Allergens = ["молоко"] }), Is.Null);
        Assert.That(CatalogPreparation.Prepare(Recipe(), Result(), new() { Restrictions = ["vegan"] }), Is.Null);
        Assert.That(CatalogPreparation.Prepare(Recipe(), Result(), new() { ExcludedProductIds = [7] }), Is.Null);
        Assert.That(CatalogPreparation.Prepare(Recipe(), Result() with { Status = "Partial" }, new()), Is.Null);
    }

    [Test]
    public void SaucesAreProcessedButAreNotStandaloneMeals()
    {
        var recipe = Recipe();
        recipe.SourceCategory = "sauces";
        Assert.That(CatalogPreparation.Prepare(recipe, Result(), new()), Is.Null);
    }
}
