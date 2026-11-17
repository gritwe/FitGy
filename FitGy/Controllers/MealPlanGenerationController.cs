using FitGy.Data;
using FitGy.DTOs;
using FitGy.Models;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

namespace FitGy.Controllers;

[ApiController]
[Route("api/meal-plans")]
[Authorize]
public class MealPlanGenerationController(
    FitGyDbContext context, RecipePlanningService recipePlanning, MealPlanBuilder builder) : ControllerBase
{
    [HttpPost("generate")]
    public async Task<IActionResult> Generate(MealPlanGenerationRequest request, CancellationToken cancellationToken)
    {
        if (request.DurationDays is not (7 or 14 or 28))
            return BadRequest("Продолжительность должна составлять 7, 14 или 28 дней.");

        if (request.StartDate == default ||
            request.StartDate.DayNumber > DateOnly.MaxValue.DayNumber - request.DurationDays + 1)
            return BadRequest("Укажите дату начала, допустимую для выбранной продолжительности.");

        if (!string.IsNullOrWhiteSpace(request.DietaryRestrictions) ||
            !string.IsNullOrWhiteSpace(request.FoodPreferences))
            return BadRequest("Сначала сохраните ограничения и предпочтения в настройках питания.");

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
            return Unauthorized();

        var settings = await context.NutritionSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        if (settings == null)
            return Conflict(new { code = "nutrition_settings_required", message = "Сначала сохраните настройки питания." });

        if (!string.IsNullOrWhiteSpace(request.Goal) &&
            !string.Equals(request.Goal.Trim(), settings.Goal, StringComparison.OrdinalIgnoreCase))
            return BadRequest("Цель запроса должна совпадать с сохранённой целью питания.");

        var candidates = await recipePlanning.GetCandidatesAsync(settings, cancellationToken);
        var result = builder.Build(candidates, settings, request.StartDate, request.DurationDays, request.MealsPerDay);
        if (result.MissingMealTypes.Count > 0)
            return Conflict(new
            {
                code = "insufficient_recipes",
                message = "Для некоторых приёмов пищи нет проверенных рецептов с учётом ваших ограничений.",
                missingMealTypes = result.MissingMealTypes
            });

        var plan = new MealPlan
        {
            UserId = userId,
            Goal = settings.Goal,
            DailyCalories = settings.DailyCalories,
            Proteins = settings.Proteins,
            Fats = settings.Fats,
            Carbohydrates = settings.Carbohydrates,
            StartDate = request.StartDate,
            EndDate = request.StartDate.AddDays(request.DurationDays - 1),
            Status = "generated"
        };

        var meals = new List<Meal>();
        var items = new List<MealItem>();
        foreach (var selection in result.Selections)
        {
            var meal = new Meal
            {
                MealPlan = plan,
                Date = selection.Date,
                Time = selection.Time,
                MealType = selection.Type
            };
            var recipe = selection.Recipe;
            var value = recipe.NutritionPerPortion;
            meals.Add(meal);
            items.Add(new MealItem
            {
                Meal = meal,
                ReceptId = recipe.RecipeId,
                Quantity = selection.Portions,
                PlannedRecipeName = recipe.Name,
                PlannedCookingMethod = recipe.CookingMethod,
                PlannedIngredientsJson = JsonSerializer.Serialize(recipe.Ingredients),
                GramsPerPortion = recipe.PortionGrams,
                CaloriesPerPortion = value.Calories,
                ProteinsPerPortion = value.Proteins,
                FatsPerPortion = value.Fats,
                CarbohydratesPerPortion = value.Carbohydrates
            });
        }

        context.MealItems.AddRange(items);
        await context.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetDays), new { id = plan.Id }, MealPlanDaysResponse.From(plan, meals, items));
    }

    [HttpGet("{id:int}/days")]
    public async Task<IActionResult> GetDays(int id, CancellationToken cancellationToken)
    {
        var plan = await context.MealPlans.AsNoTracking().VisibleTo(User)
            .SingleOrDefaultAsync(plan => plan.Id == id, cancellationToken);
        if (plan == null)
            return NotFound();

        var meals = await context.Meals.AsNoTracking()
            .Where(meal => meal.MealPlanId == id)
            .ToListAsync(cancellationToken);
        var items = await context.MealItems.AsNoTracking()
            .Where(item => item.Meal.MealPlanId == id)
            .Include(item => item.Recept).Include(item => item.ProductFood)
            .ToListAsync(cancellationToken);
        return Ok(MealPlanDaysResponse.From(plan, meals, items));
    }
}
