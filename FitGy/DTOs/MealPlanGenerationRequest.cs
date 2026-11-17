using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public class MealPlanGenerationRequest
{
    [Range(3, 4)]
    public int MealsPerDay { get; set; } = 4;

    public int DurationDays { get; set; } = 7;
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    // Старые клиенты могут прислать цель, совпадающую с сохранённой.
    public string? Goal { get; set; }
    public string? DietaryRestrictions { get; set; }
    public string? FoodPreferences { get; set; }
}
