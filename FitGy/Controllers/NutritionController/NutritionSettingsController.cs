using FitGy.Data;
using FitGy.Models.Nutrition;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/nutrition-settings")]
public class NutritionSettingsController(FitGyDbContext context, CalorieCalculationService calculator) : ControllerBase
{
    public record SettingsRequest(
        [Required, StringLength(32)] string Goal,
        [Required, StringLength(32)] string ActivityLevel,
        [MaxLength(100)] string[]? Preferences,
        [MaxLength(200)] int[]? ExcludedProductIds,
        [MaxLength(100)] string[]? Allergens,
        [MaxLength(100)] string[]? Restrictions);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
            return Unauthorized();

        var settings = await context.NutritionSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        return settings == null ? NotFound() : Ok(ToResponse(settings));
    }

    [HttpPut]
    public async Task<IActionResult> Save(SettingsRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
            return Unauthorized();

        var profile = await context.ProfileUsers.AsNoTracking().Include(p => p.User)
            .SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (profile == null)
            return BadRequest("Сначала заполните профиль.");

        var goal = request.Goal.Trim().ToLowerInvariant();
        var activity = request.ActivityLevel.Trim().ToLowerInvariant();
        var days = await context.TrainingSettings.Where(settings => settings.UserId == userId)
            .Select(settings => (int?)settings.DaysPerWeek).SingleOrDefaultAsync(cancellationToken);
        var (target, error) = calculator.TryCalculate(profile, goal, activity, trainingDays: days);
        if (target == null)
            return BadRequest(error);

        var preferences = RecipePlanningService.NormalizeTags(request.Preferences);
        var allergens = RecipePlanningService.NormalizeTags(request.Allergens);
        var restrictions = RecipePlanningService.NormalizeTags(request.Restrictions);
        if (preferences.Concat(allergens).Concat(restrictions).Any(value => value.Length > 100))
            return BadRequest("Используйте не более 100 символов для каждого значения.");

        var excluded = (request.ExcludedProductIds ?? []).Distinct().Order().ToArray();
        if (await context.ProductFoods.CountAsync(p => excluded.Contains(p.Id), cancellationToken) != excluded.Length)
            return BadRequest("Некоторые исключённые продукты отсутствуют в справочнике.");

        var calculatedAt = DateTime.UtcNow;
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "NutritionSettings" (
                "UserId", "Goal", "ActivityLevel", "Preferences", "ExcludedProductIds", "Allergens", "Restrictions",
                "DailyCalories", "Proteins", "Fats", "Carbohydrates", "CalculatedAtUtc")
            VALUES ({userId}, {goal}, {activity}, {preferences}, {excluded}, {allergens}, {restrictions},
                {target.DailyCalories}, {target.Proteins}, {target.Fats}, {target.Carbohydrates}, {calculatedAt})
            ON CONFLICT ("UserId") DO UPDATE SET
                "Goal" = EXCLUDED."Goal", "ActivityLevel" = EXCLUDED."ActivityLevel",
                "Preferences" = EXCLUDED."Preferences", "ExcludedProductIds" = EXCLUDED."ExcludedProductIds",
                "Allergens" = EXCLUDED."Allergens", "Restrictions" = EXCLUDED."Restrictions",
                "DailyCalories" = EXCLUDED."DailyCalories", "Proteins" = EXCLUDED."Proteins",
                "Fats" = EXCLUDED."Fats", "Carbohydrates" = EXCLUDED."Carbohydrates",
                "CalculatedAtUtc" = EXCLUDED."CalculatedAtUtc"
            """, cancellationToken);

        return Ok(ToResponse(new NutritionSettings
        {
            Goal = goal,
            ActivityLevel = activity,
            Preferences = preferences,
            ExcludedProductIds = excluded,
            Allergens = allergens,
            Restrictions = restrictions,
            DailyCalories = target.DailyCalories,
            Proteins = target.Proteins,
            Fats = target.Fats,
            Carbohydrates = target.Carbohydrates,
            CalculatedAtUtc = calculatedAt
        }));
    }

    private static object ToResponse(NutritionSettings settings) => new
    {
        settings.Goal, settings.ActivityLevel, settings.Preferences, settings.ExcludedProductIds,
        settings.Allergens, settings.Restrictions, settings.DailyCalories,
        settings.Proteins, settings.Fats, settings.Carbohydrates, settings.CalculatedAtUtc
    };
}
