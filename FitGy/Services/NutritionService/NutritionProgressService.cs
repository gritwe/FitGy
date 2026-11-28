using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class NutritionProgressService(FitGyDbContext db)
{
    public sealed record DayReport(DateOnly Date, int PlannedMeals, int EatenMeals,
        int SkippedMeals, NutritionValues? PlannedNutrition,
        NutritionValues? EatenNutrition, int ItemsWithoutNutrition);
    public sealed record Report(DateOnly From, DateOnly To, int? DailyCalorieTarget,
        int PlannedMeals, int EatenMeals, int SkippedMeals,
        NutritionValues? PlannedNutrition, NutritionValues? EatenNutrition,
        int ItemsWithoutNutrition, IReadOnlyList<DayReport> Days)
    {
        public int TotalMeals => PlannedMeals + EatenMeals + SkippedMeals;
        public decimal? CompletionPercent => TotalMeals == 0 ? null : Math.Round(100m * EatenMeals / TotalMeals, 1);
    }

    private sealed record MealRow(int Id, DateOnly Date, string Status);
    private sealed record ItemRow(int MealId, decimal Quantity,
        decimal? Calories, decimal? Proteins, decimal? Fats, decimal? Carbohydrates);

    public async Task<Report> GetAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        var mealsInPeriod = db.Meals.AsNoTracking().Where(meal => meal.Date >= from && meal.Date <= to);
        var userMeals = from meal in mealsInPeriod
                        join plan in db.MealPlans on meal.MealPlanId equals plan.Id
                        where plan.UserId == userId
                        select meal;
        var meals = await userMeals
            .Select(m => new MealRow(m.Id, m.Date, m.ConsumptionStatus))
            .ToListAsync(ct);
        var mealIds = userMeals.Select(meal => meal.Id);
        var items = await db.MealItems.AsNoTracking()
            .Where(item => mealIds.Contains(item.MealId))
            .Select(i => new ItemRow(i.MealId, i.Quantity,
                i.CaloriesPerPortion, i.ProteinsPerPortion,
                i.FatsPerPortion, i.CarbohydratesPerPortion))
            .ToListAsync(ct);
        var target = await db.NutritionSettings.AsNoTracking()
            .Where(s => s.UserId == userId).Select(s => (int?)s.DailyCalories)
            .SingleOrDefaultAsync(ct);
        var itemsByMeal = items.GroupBy(i => i.MealId)
            .ToDictionary(g => g.Key, g => g.ToArray());

        static NutritionValues? Values(ItemRow item) =>
            item.Calories is decimal calories && item.Proteins is decimal proteins &&
            item.Fats is decimal fats && item.Carbohydrates is decimal carbs
                ? new NutritionValues(calories * item.Quantity, proteins * item.Quantity,
                    fats * item.Quantity, carbs * item.Quantity) : null;

        var days = meals.GroupBy(m => m.Date).OrderBy(g => g.Key).Select(group =>
        {
            var allItems = group.SelectMany(m => itemsByMeal.GetValueOrDefault(m.Id) ?? []).ToArray();
            var eatenItems = group.Where(m => m.Status == "eaten")
                .SelectMany(m => itemsByMeal.GetValueOrDefault(m.Id) ?? []).ToArray();
            return new DayReport(group.Key,
                group.Count(m => m.Status == "planned"),
                group.Count(m => m.Status == "eaten"),
                group.Count(m => m.Status == "skipped"),
                MealSnapshotService.Sum(allItems.Select(Values)),
                MealSnapshotService.Sum(eatenItems.Select(Values)),
                allItems.Count(i => Values(i) == null));
        }).ToArray();

        return new Report(from, to, target,
            days.Sum(d => d.PlannedMeals), days.Sum(d => d.EatenMeals),
            days.Sum(d => d.SkippedMeals),
            MealSnapshotService.Sum(days.Select(d => d.PlannedNutrition)),
            MealSnapshotService.Sum(days.Select(d => d.EatenNutrition)),
            days.Sum(d => d.ItemsWithoutNutrition), days);
    }
}
