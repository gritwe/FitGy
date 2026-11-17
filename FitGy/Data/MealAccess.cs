using FitGy.Models;
using System.Security.Claims;

namespace FitGy.Data;

public static class MealAccess
{
    public static IQueryable<MealPlan> VisibleTo(this IQueryable<MealPlan> plans, ClaimsPrincipal user)
    {
        var (userId, admin) = Scope(user);
        return plans.Where(plan => (userId != null && plan.UserId == userId) ||
                                   (admin && plan.UserId == null));
    }

    public static IQueryable<Meal> VisibleTo(this IQueryable<Meal> meals, ClaimsPrincipal user)
    {
        var (userId, admin) = Scope(user);
        return meals.Where(meal => (userId != null && meal.MealPlan.UserId == userId) ||
                                   (admin && meal.MealPlan.UserId == null));
    }

    public static IQueryable<MealItem> VisibleTo(this IQueryable<MealItem> items, ClaimsPrincipal user)
    {
        var (userId, admin) = Scope(user);
        return items.Where(item => (userId != null && item.Meal.MealPlan.UserId == userId) ||
                                   (admin && item.Meal.MealPlan.UserId == null));
    }

    private static (string? UserId, bool Admin) Scope(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return (null, false);

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrWhiteSpace(userId) ? (null, false) : (userId, user.IsInRole("Admin"));
    }
}
