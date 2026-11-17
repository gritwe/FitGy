using FitGy.Models;

namespace FitGy.Services;

public class MealPlanBuilder
{
    private record Slot(string Type, TimeOnly Time, decimal Share);
    private record Component(string[] Kinds, decimal Share);
    private record Choice(PlanningRecipe Recipe, decimal Portions);
    private record Menu(List<Choice> Choices, NutritionValues Nutrition, decimal PreferenceCost);
    public record Selection(DateOnly Date, string Type, TimeOnly Time, PlanningRecipe Recipe, decimal Portions);
    public record Result(IReadOnlyList<Selection> Selections, IReadOnlyList<string> MissingMealTypes);

    public Result Build(IReadOnlyList<PlanningRecipe> candidates, NutritionSettings settings,
        DateOnly startDate, int durationDays, int mealsPerDay)
    {
        var slots = Slots(mealsPerDay);
        var pools = slots.ToDictionary(slot => slot.Type, slot =>
            candidates.Where(recipe => recipe.MealTypes.Contains(slot.Type) && recipe.MealRole != "drink")
                .OrderBy(recipe => recipe.RecipeId).ToArray());
        var missing = slots.Where(slot => pools[slot.Type].Length == 0).Select(slot => slot.Type).ToArray();
        if (missing.Length > 0) return new([], missing);

        var target = new NutritionValues(settings.DailyCalories, settings.Proteins, settings.Fats, settings.Carbohydrates);
        var preferences = RecipePlanningService.NormalizeTags(settings.Preferences);
        var preferenceScores = candidates.ToDictionary(recipe => recipe.RecipeId,
            recipe => preferences.Count(tag => recipe.Name.ToLowerInvariant().Contains(tag) ||
                recipe.Ingredients.Any(i => i.Name.ToLowerInvariant().Contains(tag))));
        var history = new Dictionary<int, List<int>>();
        var selections = new List<Selection>();
        for (var day = 0; day < durationDays; day++)
        {
            var today = new List<Selection>();
            var remaining = target;
            var remainingShare = 1m;
            foreach (var slot in slots)
            {
                var desired = Scale(remaining, slot.Share / remainingShare);
                var drink = SelectDrink(candidates, slot.Type, day, history);
                var foodTarget = drink == null ? desired : Subtract(desired, drink.NutritionPerPortion);
                var components = Components(slot.Type, day, pools[slot.Type], foodTarget.Calories);
                var totalShare = components.Sum(component => component.Share);
                var menus = new List<Menu> { new([], new(0, 0, 0, 0), 0) };
                var accumulatedShare = 0m;
                foreach (var component in components)
                {
                    var pool = pools[slot.Type].Where(recipe => component.Kinds.Contains(Kind(recipe))).ToArray();
                    pool = Diverse(pool, day, history);
                    var componentTarget = Scale(foodTarget, component.Share / totalShare);
                    var options = pool.SelectMany(recipe => Portions(recipe).Select(portions => new Choice(recipe, portions)))
                        .OrderBy(choice => Distance(Scale(choice.Recipe.NutritionPerPortion, choice.Portions),
                            componentTarget, target) + PreferenceCost(choice.Recipe, preferenceScores, history))
                        .ThenBy(choice => choice.Recipe.RecipeId).ThenBy(choice => choice.Portions)
                        .GroupBy(choice => choice.Recipe.RecipeId).Take(12)
                        .SelectMany(group => group.Take(3)).ToArray();
                    accumulatedShare += component.Share;
                    var partialTarget = Scale(foodTarget, accumulatedShare / totalShare);
                    menus = menus.SelectMany(menu => options
                        .Where(option => menu.Choices.All(choice => choice.Recipe.RecipeId != option.Recipe.RecipeId))
                        .Select(option => new Menu([.. menu.Choices, option],
                            Add(menu.Nutrition, Scale(option.Recipe.NutritionPerPortion, option.Portions)),
                            menu.PreferenceCost + PreferenceCost(option.Recipe, preferenceScores, history))))
                        .OrderBy(menu => Distance(menu.Nutrition, partialTarget, target) + menu.PreferenceCost)
                        .Take(12).ToList();
                }

                // При очень узком наборе одинаковое блюдо не дублируется в двух компонентах.
                if (menus.Count == 0)
                {
                    var fallback = Diverse(pools[slot.Type], day, history)
                        .SelectMany(recipe => Portions(recipe).Select(portions => new Choice(recipe, portions)))
                        .OrderBy(choice => Distance(Scale(choice.Recipe.NutritionPerPortion, choice.Portions), foodTarget, target))
                        .First();
                    menus.Add(new([fallback], Scale(fallback.Recipe.NutritionPerPortion, fallback.Portions), 0));
                }
                var chosen = menus.OrderBy(menu => Distance(menu.Nutrition, foodTarget, target) + menu.PreferenceCost).First();
                foreach (var choice in chosen.Choices)
                    today.Add(new(startDate.AddDays(day), slot.Type, slot.Time, choice.Recipe, choice.Portions));
                if (drink != null) today.Add(new(startDate.AddDays(day), slot.Type, slot.Time, drink, 1));
                foreach (var selection in today.Where(selection => selection.Type == slot.Type))
                {
                    remaining = Subtract(remaining, Scale(selection.Recipe.NutritionPerPortion, selection.Portions));
                    if (!history.TryGetValue(selection.Recipe.RecipeId, out var days))
                        history[selection.Recipe.RecipeId] = days = [];
                    days.Add(day);
                }
                remainingShare -= slot.Share;
            }
            ImproveDay(today, target);
            selections.AddRange(today);
        }
        return new(selections, []);
    }

    private static string Kind(PlanningRecipe recipe) =>
        recipe.Kind == "generic" && recipe.MealRole == "side" ? "side" : recipe.Kind;

    private static Component[] Components(string type, int day, PlanningRecipe[] pool, decimal calories)
    {
        Component[] proposed = type switch
        {
            "breakfast" => (day % 4) switch
            {
                0 => [new(["porridge"], 0.55m), new(["eggs", "curd"], 0.45m)],
                1 => [new(["eggs"], 0.65m), new(["sandwich"], 0.35m)],
                2 => [new(["curd", "pancakes"], 0.6m), new(["porridge"], 0.4m)],
                _ => [new(["sandwich"], 0.4m), new(["eggs", "curd"], 0.6m)]
            },
            "lunch" => day % 3 == 2 && calories >= 600
                ? [new(["soup"], 0.22m), new(["hot"], 0.5m), new(["salad"], 0.18m), new(["dessert"], 0.1m)]
                : [new(["soup"], 0.25m), new(["hot"], 0.55m), new(["salad"], 0.2m)],
            "dinner" => [new(["hot"], 0.75m), new(["salad"], 0.25m)],
            _ => (day % 3) switch
            {
                0 => [new(["curd"], 0.65m), new(["fruit"], 0.35m)],
                1 => [new(["sandwich", "snack"], 0.75m), new(["fruit"], 0.25m)],
                _ => [new(["curd", "pancakes"], 0.65m), new(["dessert"], 0.35m)]
            }
        };
        var available = proposed.Where(component => pool.Any(recipe => component.Kinds.Contains(Kind(recipe)))).ToArray();
        if (available.Length > 0)
        {
            var genericMains = pool.Any(recipe => recipe.Kind == "generic" && recipe.MealRole == "main");
            if (genericMains && available.All(component => !component.Kinds.Contains("generic")) &&
                !available.Any(component => component.Kinds.Any(kind => kind is "hot" or "porridge" or "eggs" or "curd" or "pancakes" or "sandwich")))
                return [new(["generic"], 0.75m), .. available];
            return available;
        }

        var mains = pool.Where(recipe => recipe.MealRole == "main").ToArray();
        var kinds = (mains.Length > 0 ? mains : pool).Select(recipe => Kind(recipe)).Distinct().ToArray();
        if (calories >= 250 && mains.Length > 0 && pool.Any(recipe => recipe.MealRole == "side" && !kinds.Contains(Kind(recipe))))
            return [new(kinds, 0.8m), new(pool.Where(recipe => recipe.MealRole == "side")
                .Select(recipe => Kind(recipe)).Except(kinds).Distinct().ToArray(), 0.2m)];
        return [new(kinds, 1)];
    }

    private static PlanningRecipe[] Diverse(PlanningRecipe[] pool, int day, Dictionary<int, List<int>> history)
    {
        var fresh = pool.Where(recipe => !history.TryGetValue(recipe.RecipeId, out var days) ||
            (days.All(previous => day - previous >= 3) && days.Count(previous => day - previous < 7) < 2)).ToArray();
        if (fresh.Length > 0) return fresh;
        var least = pool.Min(recipe => history.GetValueOrDefault(recipe.RecipeId)?.Count ?? 0);
        return pool.Where(recipe => (history.GetValueOrDefault(recipe.RecipeId)?.Count ?? 0) == least).ToArray();
    }

    private static decimal PreferenceCost(PlanningRecipe recipe, Dictionary<int, int> preferences,
        Dictionary<int, List<int>> history) =>
        (history.GetValueOrDefault(recipe.RecipeId)?.Count ?? 0) * 0.025m -
        Math.Min(3, preferences[recipe.RecipeId]) * 0.015m;

    private static PlanningRecipe? SelectDrink(IReadOnlyList<PlanningRecipe> candidates, string type, int day,
        Dictionary<int, List<int>> history) =>
        candidates.Where(recipe => recipe.MealRole == "drink" && recipe.MealTypes.Contains(type) &&
                recipe.NutritionPerPortion.Calories <= 60)
            .OrderBy(recipe => history.GetValueOrDefault(recipe.RecipeId)?.Count ?? 0)
            .ThenByDescending(recipe => recipe.ProductId.HasValue)
            .ThenBy(recipe => recipe.RecipeId).FirstOrDefault();

    private static decimal[] Portions(PlanningRecipe recipe)
    {
        var range = recipe.Kind switch
        {
            "soup" => (200m, 350m, 50m),
            "porridge" => (150m, 300m, 50m),
            "eggs" or "curd" or "pancakes" => (100m, 250m, 25m),
            "sandwich" => (60m, 180m, 30m),
            "hot" => (150m, 400m, 50m),
            "salad" => (80m, 200m, 40m),
            "dessert" => (30m, 90m, 15m),
            "fruit" or "snack" => (100m, 250m, 50m),
            _ => (0m, 0m, 0m)
        };
        if (range.Item3 == 0 || recipe.PortionGrams <= 0)
            return Enumerable.Range(2, 7).Select(step => step / 4m).ToArray();
        var values = new List<decimal>();
        for (var grams = range.Item1; grams <= range.Item2; grams += range.Item3)
            values.Add(grams / recipe.PortionGrams);
        return values.ToArray();
    }

    private static void ImproveDay(List<Selection> selections, NutritionValues target)
    {
        var total = selections.Aggregate(new NutritionValues(0, 0, 0, 0),
            (sum, selection) => Add(sum, Scale(selection.Recipe.NutritionPerPortion, selection.Portions)));
        for (var pass = 0; pass < 4; pass++)
        {
            for (var index = 0; index < selections.Count; index++)
            {
                var selection = selections[index];
                if (selection.Recipe.MealRole == "drink") continue;
                var baseline = Subtract(total, Scale(selection.Recipe.NutritionPerPortion, selection.Portions));
                var best = selection.Portions;
                var bestScore = Distance(total, target, target);
                foreach (var portions in Portions(selection.Recipe))
                {
                    var proposed = Add(baseline, Scale(selection.Recipe.NutritionPerPortion, portions));
                    var score = Distance(proposed, target, target);
                    // Сохраняем долю каждого приёма при общей корректировке дня.
                    var currentMeal = selections.Where(s => s.Type == selection.Type)
                        .Sum(s => s.Recipe.NutritionPerPortion.Calories * s.Portions);
                    var mealCalories = currentMeal + selection.Recipe.NutritionPerPortion.Calories * (portions - selection.Portions);
                    if (mealCalories < target.Calories * 0.06m || mealCalories > target.Calories * 0.48m) continue;
                    if (score < bestScore) { best = portions; bestScore = score; }
                }
                selections[index] = selection with { Portions = best };
                total = Add(baseline, Scale(selection.Recipe.NutritionPerPortion, best));
            }
        }
    }

    private static Slot[] Slots(int mealsPerDay) => mealsPerDay switch
    {
        3 => [new("breakfast", new(8, 0), 0.30m), new("lunch", new(13, 0), 0.40m), new("dinner", new(19, 0), 0.30m)],
        4 => [new("breakfast", new(8, 0), 0.27m), new("lunch", new(13, 0), 0.36m),
            new("snack", new(16, 0), 0.12m), new("dinner", new(19, 0), 0.25m)],
        _ => throw new ArgumentOutOfRangeException(nameof(mealsPerDay))
    };

    public static decimal Distance(NutritionValues actual, NutritionValues desired, NutritionValues daily) =>
        5 * Delta(actual.Calories, desired.Calories, daily.Calories) +
        2 * Delta(actual.Proteins, desired.Proteins, daily.Proteins) +
        Delta(actual.Fats, desired.Fats, daily.Fats) + Delta(actual.Carbohydrates, desired.Carbohydrates, daily.Carbohydrates);
    private static decimal Delta(decimal actual, decimal desired, decimal daily) => Math.Abs(actual - desired) / Math.Max(1, daily);
    public static NutritionValues Scale(NutritionValues value, decimal factor) =>
        new(value.Calories * factor, value.Proteins * factor, value.Fats * factor, value.Carbohydrates * factor);
    private static NutritionValues Add(NutritionValues left, NutritionValues right) =>
        new(left.Calories + right.Calories, left.Proteins + right.Proteins, left.Fats + right.Fats, left.Carbohydrates + right.Carbohydrates);
    private static NutritionValues Subtract(NutritionValues left, NutritionValues right) =>
        new(left.Calories - right.Calories, left.Proteins - right.Proteins, left.Fats - right.Fats, left.Carbohydrates - right.Carbohydrates);
}
