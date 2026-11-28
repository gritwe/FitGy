using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using FitGy.Models.Nutrition;

namespace FitGy.Data;

public static class MealAccess
{
    public const string MarkedMealMessage = "Снимите отметку с приёма пищи, чтобы изменить его состав.";

    public static Task LockMealAsync(this FitGyDbContext context, int mealId, CancellationToken ct = default) =>
        context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(180942312, {mealId})", ct);

    public static IQueryable<MealPlan> VisibleTo(this IQueryable<MealPlan> plans, ClaimsPrincipal user)
    {
        var (userId, admin) = Scope(user);
        return plans.Where(plan => (userId != null && plan.UserId == userId) ||
                                   (admin && plan.UserId == null));
    }

    public static IQueryable<Meal> VisibleTo(this IQueryable<Meal> meals,
        IQueryable<MealPlan> plans, ClaimsPrincipal user)
    {
        var planIds = plans.VisibleTo(user).Select(plan => plan.Id);
        return meals.Where(meal => planIds.Contains(meal.MealPlanId));
    }

    public static IQueryable<MealItem> VisibleTo(this IQueryable<MealItem> items,
        IQueryable<Meal> visibleMeals)
    {
        var mealIds = visibleMeals.Select(meal => meal.Id);
        return items.Where(item => mealIds.Contains(item.MealId));
    }

    private static (string? UserId, bool Admin) Scope(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return (null, false);

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrWhiteSpace(userId) ? (null, false) : (userId, user.IsInRole("Admin"));
    }
}
