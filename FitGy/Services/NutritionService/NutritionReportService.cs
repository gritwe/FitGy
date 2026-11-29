using FitGy.Models.Nutrition;

namespace FitGy.Services;

public record ShoppingProduct(int ProductId, string Name, decimal Grams);
public record ShoppingReport(IReadOnlyList<ShoppingProduct> Products, IReadOnlyList<int> UnresolvedItemIds);
public record ConsumptionReport(int Planned, int Eaten, int Skipped, int Unmarked,
    NutritionValues? PlannedNutrition, NutritionValues? EatenNutrition, IReadOnlyList<int> ConfirmedMealIds);

public static class NutritionReportService
{
    public static ShoppingReport Shopping(IEnumerable<MealItemSnapshot> items)
    {
        var products = new Dictionary<int, ShoppingProduct>();
        var unresolved = new List<int>();
        foreach (var snapshot in items)
        {
            var item = snapshot.Item;
            if (snapshot.Ingredients.Count == 0)
            {
                unresolved.Add(item.Id);
                continue;
            }

            foreach (var ingredient in snapshot.Ingredients.OrderBy(ingredient => ingredient.Position))
            {
                var grams = ingredient.GramsPerPortion * item.Quantity;
                var previous = products.GetValueOrDefault(ingredient.ProductId);
                products[ingredient.ProductId] = new(ingredient.ProductId, ingredient.Name,
                    (previous?.Grams ?? 0) + grams);
            }
        }
        return new(products.Values.OrderBy(product => product.Name, StringComparer.Ordinal).ToArray(), unresolved);
    }

    public static ConsumptionReport Statistics(IReadOnlyList<Meal> meals, IReadOnlyList<MealItem> items)
    {
        var eatenIds = meals.Where(meal => meal.ConsumptionStatus == "eaten").Select(meal => meal.Id).ToHashSet();
        return new(meals.Count, eatenIds.Count, meals.Count(meal => meal.ConsumptionStatus == "skipped"),
            meals.Count(meal => meal.ConsumptionStatus == "planned"),
            MealSnapshotService.Sum(items.Select(MealSnapshotService.Nutrition)),
            MealSnapshotService.Sum(items.Where(item => eatenIds.Contains(item.MealId)).Select(MealSnapshotService.Nutrition)),
            eatenIds.Order().ToArray());
    }

    public static string Csv(ShoppingReport report)
    {
        static string Cell(string value)
        {
            if (value.TrimStart().StartsWith('=') || value.TrimStart().StartsWith('+') ||
                value.TrimStart().StartsWith('-') || value.TrimStart().StartsWith('@'))
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return "Продукт;Количество;Единица\r\n" + string.Join("\r\n", report.Products.Select(product =>
            $"{Cell(product.Name)};{product.Grams.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)};г"));
    }
}
