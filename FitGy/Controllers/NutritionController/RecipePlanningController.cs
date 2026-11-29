using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class RecipePlanningController(
    FitGyDbContext context, RecipeNutritionService nutrition, RecipePlanningService planning) : ControllerBase
{
    public record ReviewRequest(
        [MinLength(1), MaxLength(4)] string[] MealTypes,
        [Range(typeof(decimal), "0.001", "1000000", ParseLimitsInInvariantCulture = true)] decimal CookedYieldGrams,
        [Required, StringLength(2000)] string Evidence);

    [HttpGet("recepts/{id:int}/planning-review")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetReview(int id, CancellationToken cancellationToken)
    {
        var review = await context.RecipePlanningReviews.AsNoTracking().Where(r => r.ReceptId == id)
            .Select(r => new ReviewRequest(r.MealTypes, r.CookedYieldGrams, r.Evidence))
            .SingleOrDefaultAsync(cancellationToken);
        return review is null ? NotFound() : Ok(review);
    }

    [HttpPut("recepts/{id:int}/planning-review")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveReview(int id, ReviewRequest request, CancellationToken cancellationToken)
    {
        var reviewer = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (reviewer == null)
            return Unauthorized();

        var mealTypes = RecipePlanningService.NormalizeTags(request.MealTypes);

        if (mealTypes.Length == 0 || !mealTypes.All(RecipePlanningService.IsMealType))
            return BadRequest("Укажите типы приёмов пищи: breakfast, lunch, dinner, snack.");

        var recipe = await nutrition.LoadAsync(id, cancellationToken);
        if (recipe == null)
            return NotFound();

        var result = await nutrition.CalculateAsync(recipe, cancellationToken);
        if (!RecipePlanningService.CanReview(result))
            return Conflict("Укажите порции и проверьте точные количества всех сопоставленных ингредиентов.");

        var fingerprint = RecipePlanningService.Fingerprint(recipe, result);
        var reviewedAt = DateTime.UtcNow;
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "RecipePlanningReviews" (
                "ReceptId", "MealTypes", "CookedYieldGrams",
                "Evidence", "Fingerprint", "ReviewedAtUtc", "ReviewedBy")
            VALUES ({id}, {mealTypes}, {request.CookedYieldGrams},
                {request.Evidence.Trim()}, {fingerprint}, {reviewedAt}, {reviewer})
            ON CONFLICT ("ReceptId") DO UPDATE SET
                "MealTypes" = EXCLUDED."MealTypes",
                "CookedYieldGrams" = EXCLUDED."CookedYieldGrams",
                "Evidence" = EXCLUDED."Evidence",
                "Fingerprint" = EXCLUDED."Fingerprint",
                "ReviewedAtUtc" = EXCLUDED."ReviewedAtUtc",
                "ReviewedBy" = EXCLUDED."ReviewedBy"
            """, cancellationToken);
        return NoContent();
    }

    [HttpGet("meal-plans/recipe-candidates")]
    [HttpGet("meal-plans/recipe-candidates/{recipeId:int}")]
    public async Task<IActionResult> GetCandidates(CancellationToken cancellationToken, int? recipeId = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
            return Unauthorized();

        var settings = await context.NutritionSettings.AsNoTracking()
            .SingleOrDefaultAsync(settings => settings.UserId == userId, cancellationToken);
        if (settings == null)
            return Conflict("Сначала сохраните настройки питания.");

        var candidates = await planning.GetCandidatesAsync(settings, cancellationToken);
        if (recipeId == null)
            return Ok(candidates);

        var recipe = candidates.SingleOrDefault(candidate => candidate.RecipeId == recipeId);
        return recipe == null ? NotFound() : Ok(new
        {
            recipe.RecipeId, recipe.Name, recipe.PortionGrams, recipe.NutritionPerPortion,
            recipe.Ingredients, recipe.CookingMethod
        });
    }
}
