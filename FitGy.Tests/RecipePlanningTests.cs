using RangeAttribute = System.ComponentModel.DataAnnotations.RangeAttribute;
using FitGy.Services;
using NUnit.Framework;
using FitGy.Models.Nutrition;
using FitGy.Controllers;

namespace FitGy.Tests;

public class RecipePlanningTests
{
    [TestCase("молоко", true)]
    [TestCase(" МОЛОКО ", true)]
    [TestCase("рыба", false)]
    [TestCase("яйцо", false)]
    public void RequiredAllergenMustBeExplicitlyVerifiedAbsent(string tag, bool expected)
    {
        Assert.That(RecipePlanningService.Allows(Review(), new NutritionSettings { Allergens = [tag] }),
            Is.EqualTo(expected));
    }

    [Test]
    public void EveryAllergenMustBeVerifiedAndPresenceOverridesAnAbsenceTag()
    {
        var review = Review();
        review.VerifiedAbsentAllergens = ["молоко", "рыба"];

        Assert.That(RecipePlanningService.Allows(review,
            new NutritionSettings { Allergens = ["молоко", "рыба"] }), Is.False);
    }

    [Test]
    public void ExclusionsRestrictionsAndUnknownProductsAreChecked()
    {
        var review = Review();
        Assert.That(RecipePlanningService.Allows(review, new NutritionSettings { Restrictions = ["vegan"] }), Is.True);
        Assert.That(RecipePlanningService.Allows(review, new NutritionSettings { Restrictions = ["gluten-free"] }), Is.False);
        Assert.That(RecipePlanningService.Allows(review, new NutritionSettings { ExcludedProductIds = [7] }), Is.False);

        review.Recept.Ingredients.Single().ProductFoodId = null;
        Assert.That(RecipePlanningService.Allows(review, new NutritionSettings()), Is.False);
    }

    [TestCase("Partial", 2, false, false)]
    [TestCase("Complete", null, false, false)]
    [TestCase("Complete", 2, true, false)]
    [TestCase("Complete", 2, false, true)]
    public void ReviewRequiresCompleteExactNutritionAndKnownServings(
        string status, int? servings, bool approximate, bool expected)
    {
        Assert.That(RecipePlanningService.CanReview(Result(status, servings, approximate)), Is.EqualTo(expected));
    }

    [Test]
    public void ReviewBecomesStaleWhenRecipeCompositionChanges()
    {
        var recipe = Review().Recept;
        var original = RecipePlanningService.Fingerprint(recipe, Result());
        recipe.Ingredients.Single().Quantity = 25;
        Assert.That(RecipePlanningService.Fingerprint(recipe, Result()), Is.Not.EqualTo(original));
    }

    [Test]
    public void ReviewBecomesStaleWhenProductNutritionOrConversionChanges()
    {
        var recipe = Review().Recept;
        var original = RecipePlanningService.Fingerprint(recipe, Result());
        var changedWeight = Result() with { IngredientWeightsInOrder = [170] };
        Assert.That(RecipePlanningService.Fingerprint(recipe, changedWeight), Is.Not.EqualTo(original));

        recipe.Ingredients.Single().ProductFood!.Calories = 180;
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

    private static RecipeNutritionResult Result(string status = "Complete", int? servings = 2, bool approximate = false)
    {
        var values = new NutritionValues(100, 10, 5, 5);
        return new RecipeNutritionResult(1, servings, status, values, values, values, 1, 1, [], approximate)
        {
            IngredientWeightsInOrder = [150]
        };
    }

    private static RecipePlanningReview Review() => new()
    {
        PresentAllergens = ["рыба"],
        VerifiedAbsentAllergens = ["молоко"],
        VerifiedRestrictions = ["vegan"],
        Recept = new Recept
        {
            Servings = 2,
            Ingredients =
            [
                new RecipeIngredient
                {
                    OriginalName = "Продукт",
                    ProductFoodId = 7,
                    Quantity = 150,
                    Unit = "г",
                    ProductFood = new ProductFood { Id = 7, Name = "Продукт", Calories = 120 }
                }
            ]
        }
    };
}
