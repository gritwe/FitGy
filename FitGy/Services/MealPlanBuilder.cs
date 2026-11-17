using FitGy.Models;

namespace FitGy.Services;

public class MealPlanBuilder
{
    private const decimal MinimumPortions = 0.5m;
    private const decimal MaximumPortions = 2m;
    private const decimal PortionStep = 0.25m;

    private record Slot(string Type, TimeOnly Time, decimal Share);
    public record Selection(DateOnly Date, string Type, TimeOnly Time, PlanningRecipe Recipe, decimal Portions);
    public record Result(IReadOnlyList<Selection> Selections, IReadOnlyList<string> MissingMealTypes);

    public Result Build(IReadOnlyList<PlanningRecipe> candidates, NutritionSettings settings,
        DateOnly startDate, int durationDays, int mealsPerDay)
    {
        var slots = Slots(mealsPerDay);
        var byType = slots.ToDictionary(slot => slot.Type,
            slot => candidates.Where(recipe => recipe.MealTypes.Contains(slot.Type) && recipe.MealRole != "drink")
                .OrderBy(recipe => recipe.RecipeId).ToArray());
        var missing = slots.Where(slot => byType[slot.Type].Length == 0).Select(slot => slot.Type).ToArray();
        if (missing.Length > 0)
            return new Result([], missing);

        var target = new NutritionValues(settings.DailyCalories, settings.Proteins,
            settings.Fats, settings.Carbohydrates);
        var preferences = RecipePlanningService.NormalizeTags(settings.Preferences);
        var matchCounts = candidates.ToDictionary(recipe => recipe.RecipeId, recipe => preferences.Count(tag =>
            Normalize(recipe.Name).Contains(tag, StringComparison.Ordinal) ||
            recipe.Ingredients.Any(ingredient => Normalize(ingredient.Name).Contains(tag, StringComparison.Ordinal))));
        var lastUsed = new Dictionary<int, int>();
        var counts = new Dictionary<int, int>();
        var selections = new List<Selection>(durationDays * mealsPerDay);

        for (var day = 0; day < durationDays; day++)
        {
            var remaining = target;
            var remainingShare = 1m;
            foreach (var slot in slots)
            {
                var slotTarget = Scale(remaining, slot.Share / remainingShare);
                var extras = new List<(PlanningRecipe Recipe, decimal Portions)>();
                var drink = candidates.Where(recipe => recipe.MealRole == "drink" &&
                    recipe.MealTypes.Contains(slot.Type) && recipe.NutritionPerPortion.Calories <= 60)
                    .OrderByDescending(recipe => recipe.ProductId.HasValue)
                    .ThenBy(recipe => counts.GetValueOrDefault(recipe.RecipeId))
                    .ThenBy(recipe => recipe.RecipeId).FirstOrDefault();
                if (drink != null)
                {
                    extras.Add((drink, 1m));
                    slotTarget = Subtract(slotTarget, drink.NutritionPerPortion);
                }

                var mains = byType[slot.Type].Where(recipe => recipe.MealRole == "main").ToArray();
                if (mains.Length == 0)
                    mains = byType[slot.Type];

                var mainIds = mains.Select(recipe => recipe.RecipeId).ToHashSet();
                var side = byType[slot.Type].Where(recipe => recipe.MealRole == "side" &&
                        !mainIds.Contains(recipe.RecipeId))
                    .SelectMany(recipe => Enumerable.Range(2, 3).Select(step => new
                    {
                        Recipe = recipe, Portions = step / 4m,
                        Score = Distance(Scale(recipe.NutritionPerPortion, step / 4m),
                            Scale(slotTarget, 0.2m), target) + counts.GetValueOrDefault(recipe.RecipeId) * 0.01m
                    }))
                    .OrderBy(option => option.Score).ThenBy(option => option.Recipe.RecipeId).FirstOrDefault();
                if (side != null && slotTarget.Calories >= 250)
                {
                    extras.Add((side.Recipe, side.Portions));
                    slotTarget = Subtract(slotTarget, Scale(side.Recipe.NutritionPerPortion, side.Portions));
                }

                PlanningRecipe? bestRecipe = null;
                var bestPortions = 0m;
                var bestScore = decimal.MaxValue;

                foreach (var recipe in mains)
                {
                    var recentPenalty = lastUsed.TryGetValue(recipe.RecipeId, out var previous)
                        ? Math.Max(0, 3 - (day - previous)) * 0.12m : 0m;
                    var preferenceBonus = Math.Min(3, matchCounts[recipe.RecipeId]) * 0.04m;
                    var frequencyPenalty = counts.GetValueOrDefault(recipe.RecipeId) * 0.015m;
                    for (var portions = MinimumPortions; portions <= MaximumPortions; portions += PortionStep)
                    {
                        var actual = Scale(recipe.NutritionPerPortion, portions);
                        var portionPenalty = Math.Abs(portions - 1) * 0.015m;
                        var score = Distance(actual, slotTarget, target)
                            + recentPenalty + frequencyPenalty + portionPenalty - preferenceBonus;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestRecipe = recipe;
                            bestPortions = portions;
                        }
                    }
                }

                selections.Add(new Selection(startDate.AddDays(day), slot.Type, slot.Time, bestRecipe!, bestPortions));
                remaining = Subtract(remaining, Scale(bestRecipe!.NutritionPerPortion, bestPortions));
                foreach (var extra in extras.OrderBy(extra => extra.Recipe.MealRole == "drink"))
                {
                    selections.Add(new Selection(startDate.AddDays(day), slot.Type, slot.Time, extra.Recipe, extra.Portions));
                    remaining = Subtract(remaining, Scale(extra.Recipe.NutritionPerPortion, extra.Portions));
                    lastUsed[extra.Recipe.RecipeId] = day;
                    counts[extra.Recipe.RecipeId] = counts.GetValueOrDefault(extra.Recipe.RecipeId) + 1;
                }
                remainingShare -= slot.Share;
                lastUsed[bestRecipe.RecipeId] = day;
                counts[bestRecipe.RecipeId] = counts.GetValueOrDefault(bestRecipe.RecipeId) + 1;
            }
        }

        return new Result(selections, []);
    }

    private static Slot[] Slots(int mealsPerDay) => mealsPerDay switch
    {
        3 => [new("breakfast", new(8, 0), 0.30m), new("lunch", new(13, 0), 0.38m),
              new("dinner", new(19, 0), 0.32m)],
        4 => [new("breakfast", new(8, 0), 0.27m), new("lunch", new(13, 0), 0.34m),
              new("snack", new(16, 0), 0.12m), new("dinner", new(19, 0), 0.27m)],
        _ => throw new ArgumentOutOfRangeException(nameof(mealsPerDay))
    };

    private static string Normalize(string value) =>
        value.Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant();

    public static decimal Distance(NutritionValues actual, NutritionValues desired, NutritionValues daily) =>
        4 * Delta(actual.Calories, desired.Calories, daily.Calories) +
        2 * Delta(actual.Proteins, desired.Proteins, daily.Proteins) +
        Delta(actual.Fats, desired.Fats, daily.Fats) +
        Delta(actual.Carbohydrates, desired.Carbohydrates, daily.Carbohydrates);

    private static decimal Delta(decimal actual, decimal desired, decimal daily) =>
        Math.Abs(actual - desired) / Math.Max(1, daily);

    public static NutritionValues Scale(NutritionValues value, decimal factor) =>
        new(value.Calories * factor, value.Proteins * factor,
            value.Fats * factor, value.Carbohydrates * factor);

    private static NutritionValues Subtract(NutritionValues left, NutritionValues right) =>
        new(left.Calories - right.Calories, left.Proteins - right.Proteins,
            left.Fats - right.Fats, left.Carbohydrates - right.Carbohydrates);
}
