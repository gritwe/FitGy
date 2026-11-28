using FitGy.DTOs;
using FitGy.Models;

namespace FitGy.Services;

public class CalorieCalculationService
{
    public static int AgeOn(DateOnly birthDate, DateOnly date)
    {
        var age = date.Year - birthDate.Year;
        return birthDate > date.AddYears(-age) ? age - 1 : age;
    }

    public (CalorieCalculationResult? Value, string? Error) TryCalculate(
        ProfileUser profile, string goal, string activityLevel = "training-frequency", DateOnly? date = null,
        int? trainingDays = null)
    {
        if (goal is not ("loss" or "maintenance" or "gain"))
            return (null, "Недопустимая цель питания.");

        if (profile.Height <= 0 || profile.Weight <= 0)
            return (null, "Укажите корректный рост и вес.");

        var age = AgeOn(profile.User.BirthDate, date ?? DateOnly.FromDateTime(DateTime.Today));
        if (age is < 18 or > 120)
            return (null, "Расчёт доступен пользователям от 18 до 120 лет.");

        var sexOffset = profile.User.Gender.Trim().ToLowerInvariant() switch
        {
            "мужской" => 5,
            "женский" => -161,
            _ => (int?)null
        };
        if (sexOffset == null)
            return (null, "Для расчёта укажите мужской или женский пол.");

        var frequency = trainingDays ?? profile.TrainingFrequency;
        if (frequency is < 0 or > 7)
            return (null, "Количество тренировок должно быть от 0 до 7.");

        var activityFactor = activityLevel switch
        {
            "sedentary" => 1.2m,
            "light" => 1.375m,
            "moderate" => 1.55m,
            "high" => 1.725m,
            "very-high" => 1.9m,
            "training-frequency" => frequency switch
            {
                0 => 1.2m,
                <= 2 => 1.375m,
                <= 4 => 1.55m,
                <= 6 => 1.725m,
                _ => 1.9m
            },
            _ => 0m
        };
        if (activityFactor == 0)
            return (null, "Недопустимый уровень активности.");

        var bmr = 10 * profile.Weight + 6.25m * profile.Height - 5 * age + sexOffset.Value;
        if (bmr <= 0)
            return (null, "Не удалось рассчитать обмен веществ по данным профиля.");

        var maintenance = Math.Round(bmr * activityFactor);
        var goalFactor = goal switch
        {
            "loss" => 0.85m,
            "gain" => 1.10m,
            _ => 1m
        };
        var daily = Math.Round(maintenance * goalFactor);

        return (new CalorieCalculationResult
        {
            Age = age,
            Bmr = Math.Round(bmr),
            ActivityFactor = activityFactor,
            MaintenanceCalories = (int)maintenance,
            DailyCalories = (int)daily,
            Proteins = (int)Math.Round(daily * 0.25m / 4),
            Fats = (int)Math.Round(daily * 0.30m / 9),
            Carbohydrates = (int)Math.Round(daily * 0.45m / 4)
        }, null);
    }
}
