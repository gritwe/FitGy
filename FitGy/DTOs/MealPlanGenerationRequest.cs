using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs
{
    public class MealPlanGenerationRequest
    {
        [Required]
        public string Goal { get; set; } = string.Empty;

        [Range(1, 6)]
        public int MealsPerDay { get; set; } = 3;

        [Range(1, 30)]
        public int DurationDays { get; set; } = 7;

        public DateOnly StartDate { get; set; } =
            DateOnly.FromDateTime(DateTime.Today);

        public string? DietaryRestrictions { get; set; }

        public string? FoodPreferences { get; set; }
    }
}