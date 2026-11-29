using FitGy.Controllers;
using FitGy.Data;
using FitGy.Models;
using FitGy.Models.Nutrition;
using Microsoft.AspNetCore.Authorization;
using NUnit.Framework;
using System.Security.Claims;

namespace FitGy.Tests;

public class MealAccessTests
{
    [TestCase("alice", "Client", true, new[] { 1 })]
    [TestCase("bob", "Client", true, new[] { 2 })]
    [TestCase("alice", "Admin", true, new[] { 1, 3 })]
    [TestCase("alice", "Admin", false, new int[0])]
    [TestCase(null, "Admin", true, new int[0])]
    public void VisibilityFollowsThePlanOwner(string? userId, string role, bool authenticated, int[] expected)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (userId != null)
            claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "test" : null));
        var plans = new[]
        {
            new MealPlan { Id = 1, UserId = "alice" },
            new MealPlan { Id = 2, UserId = "bob" },
            new MealPlan { Id = 3 }
        };
        var meals = plans.Select(plan => new Meal { Id = plan.Id, MealPlanId = plan.Id }).AsQueryable();
        var items = meals.AsEnumerable().Select(meal => new MealItem { Id = meal.Id, MealId = meal.Id }).AsQueryable();

        var visibleMeals = meals.VisibleTo(plans.AsQueryable(), principal);
        Assert.Multiple(() =>
        {
            Assert.That(plans.AsQueryable().VisibleTo(principal).Select(plan => plan.Id).ToArray(),
                Is.EqualTo(expected));
            Assert.That(visibleMeals.Select(meal => meal.Id).ToArray(), Is.EqualTo(expected));
            Assert.That(items.VisibleTo(visibleMeals).Select(item => item.Id).ToArray(), Is.EqualTo(expected));
        });
    }

    [TestCase(typeof(MealPlansController))]
    [TestCase(typeof(MealPlanGenerationController))]
    [TestCase(typeof(NutritionController))]
    [TestCase(typeof(MealItemsController))]
    public void ControllerRequiresAuthentication(Type controller)
    {
        Assert.That(controller.IsDefined(typeof(AuthorizeAttribute), inherit: true), Is.True);
    }
}
