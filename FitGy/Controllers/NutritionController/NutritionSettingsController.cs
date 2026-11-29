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
        [MaxLength(200)] int[]? PreferredProductIds,
        [MaxLength(200)] int[]? ExcludedProductIds
    );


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

        var profile = await (from entry in context.ProfileUsers.AsNoTracking()
                             join account in context.Users on entry.UserId equals account.Id
                             where entry.UserId == userId
                             select new { Entry = entry, Account = account }).SingleOrDefaultAsync(cancellationToken);
        if (profile == null)
            return BadRequest("Сначала заполните профиль.");

        var goal = request.Goal.Trim().ToLowerInvariant();
        var activity = request.ActivityLevel.Trim().ToLowerInvariant();
        var days = await context.TrainingSettings.Where(settings => settings.UserId == userId)
            .Select(settings => (int?)settings.DaysPerWeek).SingleOrDefaultAsync(cancellationToken);
        var (target, error) = calculator.TryCalculate(profile.Entry, profile.Account, goal, activity, trainingDays: days);
        if (target == null)
            return BadRequest(error);

        var preferred = (request.PreferredProductIds ?? [])
            .Distinct().Order().ToArray();

                var excluded = (request.ExcludedProductIds ?? [])
                    .Distinct().Order().ToArray();

                if (preferred.Intersect(excluded).Any())
                    return BadRequest("Продукт не может одновременно находиться в предпочтениях и ограничениях.");

                var productIds = preferred.Union(excluded).ToArray();

                if (await context.ProductFoods.CountAsync(p => productIds.Contains(p.Id), cancellationToken) != productIds.Length)
                    return BadRequest("Некоторые продукты отсутствуют в справочнике.");

        var calculatedAt = DateTime.UtcNow;
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "NutritionSettings" (
                "UserId", "Goal", "ActivityLevel",
                "PreferredProductIds", "ExcludedProductIds",
                "DailyCalories", "Proteins", "Fats",
                "Carbohydrates", "CalculatedAtUtc")
            VALUES ({userId}, {goal}, {activity},
                {preferred}, {excluded},
                {target.DailyCalories}, {target.Proteins},
                {target.Fats}, {target.Carbohydrates}, {calculatedAt})
            ON CONFLICT ("UserId") DO UPDATE SET
                "Goal" = EXCLUDED."Goal",
                "ActivityLevel" = EXCLUDED."ActivityLevel",
                "PreferredProductIds" = EXCLUDED."PreferredProductIds",
                "ExcludedProductIds" = EXCLUDED."ExcludedProductIds",
                "DailyCalories" = EXCLUDED."DailyCalories",
                "Proteins" = EXCLUDED."Proteins",
                "Fats" = EXCLUDED."Fats",
                "Carbohydrates" = EXCLUDED."Carbohydrates",
                "CalculatedAtUtc" = EXCLUDED."CalculatedAtUtc"
            """, cancellationToken);

        return Ok(ToResponse(new NutritionSettings
        {
            Goal = goal,
            ActivityLevel = activity,
            PreferredProductIds = preferred,
            ExcludedProductIds = excluded,
            DailyCalories = target.DailyCalories,
            Proteins = target.Proteins,
            Fats = target.Fats,
            Carbohydrates = target.Carbohydrates,
            CalculatedTime = calculatedAt
        }));
    }

    private static object ToResponse(NutritionSettings settings) => new
    {
        settings.Goal,
        settings.ActivityLevel,
        settings.PreferredProductIds,
        settings.ExcludedProductIds,
        settings.DailyCalories,
        settings.Proteins,
        settings.Fats,
        settings.Carbohydrates,
        settings.CalculatedTime
    };
}
