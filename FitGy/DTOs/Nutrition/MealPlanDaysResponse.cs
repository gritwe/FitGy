using FitGy.Services;

namespace FitGy.DTOs;

public class MealPlanDayResponse
{
    public DateOnly Date { get; set; }
    public int DayNumber { get; set; }
    public IReadOnlyList<MealPlanMealResponse> Meals { get; set; } = [];
    public NutritionValues? Nutrition { get; set; }
}

public class MealPlanMealResponse
{
    public int Id { get; set; }
    public string MealType { get; set; } = string.Empty;
    public TimeOnly Time { get; set; }
    public IReadOnlyList<MealPlanDishResponse> Dishes { get; set; } = [];
    public NutritionValues? Nutrition { get; set; }
    public string ConsumptionStatus { get; set; } = "planned";
    public DateTime? MarkedTime { get; set; }
}

public class MealPlanDishResponse
{
    public int Id { get; set; }
    public int? RecipeId { get; set; }
    public int? ProductId { get; set; }
    public string? Name { get; set; }
    public decimal? Portions { get; set; }
    public decimal? Grams { get; set; }
    public NutritionValues? Nutrition { get; set; }
    public string? CookingMethod { get; set; }
    public IReadOnlyList<MealPlanIngredientResponse>? Ingredients { get; set; }
}

public class MealPlanIngredientResponse
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Grams { get; set; }
    public NutritionValues? Nutrition { get; set; }
}
public class MealPlanDaysResponse
{
    public int Id { get; set; }
    public string Goal { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public NutritionValues DailyTarget { get; set; } = new(0, 0, 0, 0);
    public IReadOnlyList<MealPlanDayResponse> Days { get; set; } = [];
    public IReadOnlyList<string> BalanceWarnings { get; set; } = [];
}