
using FitGy.DTOs;
using FitGy.Models;

namespace FitGy.Services;

public class CalorieCalculationService
{
    public CalorieCalculationResult Calculate(ProfileUser profile, string goal)
    {
        var birthDate = profile.User.BirthDate;
        var today = DateOnly.FromDateTime(DateTime.Today);

        var age = today.Year - birthDate.Year;

        if (birthDate > today.AddYears(-age))
            age--;

        double bmr = profile.User.Gender.Trim().ToLowerInvariant() switch
        {
            "мужской" => 10 * (double)profile.Weight
                + 6.25 * (double)profile.Height - 5 * age + 5,

            "женский" => 10 * (double)profile.Weight
                + 6.25 * (double)profile.Height - 5 * age - 161,

            _ => 0
        };

        double activityFactor = profile.TrainingFrequency switch
        {
            0 => 1.2,
            <= 2 => 1.375,
            <= 4 => 1.55,
            <= 6 => 1.725,
            _ => 1.9
        };

        double maintenanceCalories = Math.Round(bmr * activityFactor);

        double goalFactor = goal switch
        {
            "loss" => 0.85,
            "gain" => 1.10,
            _ => 1.0
        };

        double dailyCalories = Math.Round(maintenanceCalories * goalFactor);

        double proteins = Math.Round(dailyCalories * 0.25 / 4);
        double fats = Math.Round(dailyCalories * 0.30 / 9);
        double carbohydrates = Math.Round(dailyCalories * 0.45 / 4);

        return new CalorieCalculationResult
        {
            Age = age,
            Bmr = (decimal)Math.Round(bmr),
            ActivityFactor = (decimal)activityFactor,
            MaintenanceCalories = (int)maintenanceCalories,
            DailyCalories = (int)dailyCalories,
            Proteins = (int)proteins,
            Fats = (int)fats,
            Carbohydrates = (int)carbohydrates
        };
    }
}
