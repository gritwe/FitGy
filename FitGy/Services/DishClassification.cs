using System.Text.RegularExpressions;

namespace FitGy.Services;

public static class DishClassification
{
    public static string Kind(string name, string? category)
    {
        var text = name.Trim().ToLowerInvariant();
        if (category == "drinks") return "drink";
        if (category == "soups") return "soup";
        if (category == "salads" || text.StartsWith("салат")) return "salad";
        if (category == "sauces") return "sauce";
        if (Regex.IsMatch(text, @"торт|пирожн|конфет|печень(е|я)|морожен|кекс|десерт")) return "dessert";
        if (Regex.IsMatch(text, @"\bкаша\b|мюсли|гранола"))
            return Regex.IsMatch(text, @"мяс|гриб|капуст|куриц|свинин|говядин") ? "hot" : "porridge";
        if (Regex.IsMatch(text, @"^(омлет|яичница|скрэмбл|яйца)\b")) return "eggs";
        if (category == "sandwiches" || Regex.IsMatch(text, @"^(бутерброд|тост|гренки|сэндвич|буррито)")) return "sandwich";
        if (Regex.IsMatch(text, @"^(сырник|творог|творожная запеканка|запеканка творожная)")) return "curd";
        if (Regex.IsMatch(text, @"^(блин|олад|панкейк|творожно.*олад)")) return "pancakes";
        if (Regex.IsMatch(text, @"^(фруктов|ягодн).*тарелк")) return "fruit";
        if (category is "desserts" or "cakes") return "dessert";
        if (category == "garnish") return "hot";
        if (category == "snacks") return "snack";
        return "generic";
    }

    public static string[] MealTypes(string kind) => kind switch
    {
        "porridge" or "eggs" or "curd" or "pancakes" or "sandwich" => ["breakfast", "snack"],
        "soup" or "hot" or "salad" => ["lunch", "dinner"],
        "dessert" => ["lunch", "snack"],
        "snack" or "fruit" => ["snack"],
        "drink" => ["breakfast", "lunch", "snack", "dinner"],
        _ => []
    };

    public static string Role(string kind) => kind switch
    {
        "drink" => "drink",
        "salad" or "dessert" or "fruit" or "snack" => "side",
        _ => "main"
    };
}
