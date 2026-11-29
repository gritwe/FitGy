using FitGy.Data;
using FitGy.DTOs;
using FitGy.Models;
using FitGy.Models.Nutrition;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

namespace FitGy.Controllers;

[ApiController]
[Route("api/meal-plans")]
[Authorize]
public class MealPlanGenerationController(
    FitGyDbContext context, RecipePlanningService recipePlanning, MealPlanBuilder builder, MealSnapshotHydrator hydrator,
    CalorieCalculationService calculator) : ControllerBase
{
    [HttpPost("generate")]
    public async Task<IActionResult> Generate(MealPlanGenerationRequest request, CancellationToken cancellationToken)
    {
        if (request.DurationDays is not (7 or 14 or 28))
            return BadRequest("Продолжительность должна составлять 7, 14 или 28 дней.");

        if (request.StartDate == default ||
            request.StartDate.DayNumber > DateOnly.MaxValue.DayNumber - request.DurationDays + 1)
            return BadRequest("Укажите дату начала, допустимую для выбранной продолжительности.");

        if (request.StartDate < DateOnly.FromDateTime(DateTime.Today))
            return BadRequest("Нельзя создавать план питания задним числом.");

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

        var profile = await (from entry in context.ProfileUsers.AsNoTracking()
                             join account in context.Users on entry.UserId equals account.Id
                             where entry.UserId == userId
                             select new { Entry = entry, Account = account }).SingleOrDefaultAsync(cancellationToken);
        if (profile == null) return Conflict("Сначала заполните профиль.");
        var trainingDays = await context.TrainingSettings.Where(s => s.UserId == userId)
            .Select(s => (int?)s.DaysPerWeek).SingleOrDefaultAsync(cancellationToken);
        var (target, calculationError) = calculator.TryCalculate(profile.Entry, profile.Account, settings.Goal, settings.ActivityLevel,
            trainingDays: trainingDays);
        if (target == null) return Conflict(calculationError);
        settings.DailyCalories = target.DailyCalories;
        settings.Proteins = target.Proteins;
        settings.Fats = target.Fats;
        settings.Carbohydrates = target.Carbohydrates;

        var key = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            request.StartDate, request.DurationDays, request.MealsPerDay, settings.Goal,
            settings.DailyCalories, settings.Proteins, settings.Fats, settings.Carbohydrates,
            settings.PreferredProductIds,
            settings.ExcludedProductIds
        })));
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(180942313, hashtext({userId}))", cancellationToken);
        var existing = await context.MealPlans.AsNoTracking().FirstOrDefaultAsync(
            plan => plan.UserId == userId && plan.GenerationKey == key, cancellationToken);
        if (existing != null)
        {
            await transaction.CommitAsync(cancellationToken);
            return await GetDays(existing.Id, cancellationToken);
        }

        var candidates = await recipePlanning.GetCandidatesAsync(settings, cancellationToken);
        var result = builder.Build(candidates, settings, request.StartDate, request.DurationDays, request.MealsPerDay);
        if (result.MissingMealTypes.Count > 0)
            return Conflict(new
            {
                code = "insufficient_recipes",
                message = "Для некоторых приёмов пищи нет подходящих рецептов с учётом ваших ограничений.",
                missingMealTypes = result.MissingMealTypes
            });

        var newEndDate = request.StartDate.AddDays(request.DurationDays - 1);
        var oldPlans = await context.MealPlans
            .Where(plan => plan.UserId == userId && plan.StartDate <= newEndDate && plan.EndDate >= request.StartDate)
            .ToListAsync(cancellationToken);

        foreach (var oldPlan in oldPlans)
        {
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                SELECT "Id" FROM "Meals"
                WHERE "MealPlanId" = {oldPlan.Id} AND "Date" >= {request.StartDate}
                FOR UPDATE
                """, cancellationToken);

            var oldMeals = context.Meals.Where(meal =>
                meal.MealPlanId == oldPlan.Id && meal.Date >= request.StartDate);
            if (await oldMeals.AnyAsync(meal => meal.ConsumptionStatus != "planned", cancellationToken))
                return Conflict("Новый план пересекается с отмеченными приёмами пищи.");

            var items = context.MealItems.Where(item => oldMeals.Any(meal => meal.Id == item.MealId));
            await context.MealItemIngredients
                .Where(ingredient => items.Any(item => item.Id == ingredient.MealItemId))
                .ExecuteDeleteAsync(cancellationToken);
            await items.ExecuteDeleteAsync(cancellationToken);
            await oldMeals.ExecuteDeleteAsync(cancellationToken);

            if (oldPlan.StartDate >= request.StartDate)
                context.MealPlans.Remove(oldPlan);
            else
            {
                oldPlan.EndDate = request.StartDate.AddDays(-1);
                oldPlan.GenerationKey = null;
            }
        }

        var plan = new MealPlan
        {
            UserId = userId,
            GenerationKey = key,
            Goal = settings.Goal,
            DailyCalories = settings.DailyCalories,
            Proteins = settings.Proteins,
            Fats = settings.Fats,
            Carbohydrates = settings.Carbohydrates,
            StartDate = request.StartDate,
            EndDate = newEndDate,
            Status = "generated"
        };

        context.MealPlans.Add(plan);
        await context.SaveChangesAsync(cancellationToken);

        var groups = result.Selections
            .GroupBy(selection => new { selection.Date, selection.Type, selection.Time })
            .Select(group => (Meal: new Meal
            {
                MealPlanId = plan.Id,
                Date = group.Key.Date,
                Time = group.Key.Time,
                MealType = group.Key.Type
            }, Selections: group))
            .ToArray();

        var meals = groups.Select(group => group.Meal).ToArray();
        context.Meals.AddRange(meals);
        await context.SaveChangesAsync(cancellationToken);

        var snapshots = new List<MealItemSnapshot>();
        foreach (var (meal, selections) in groups)
        {
            foreach (var selection in selections)
            {
                var item = new MealItem { MealId = meal.Id };
                snapshots.Add(MealSnapshotService.Apply(item, selection.Recipe, selection.Portions));
            }
        }

        context.MealItems.AddRange(snapshots.Select(snapshot => snapshot.Item));
        await context.SaveChangesAsync(cancellationToken);
        foreach (var snapshot in snapshots)
            MealSnapshotService.AddIngredients(context, snapshot);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return CreatedAtAction(nameof(GetDays), new { id = plan.Id }, MealPlanResponseService.From(plan, meals, snapshots));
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
        var items = await hydrator.LoadPlanItemsAsync(id, cancellationToken);
        return Ok(MealPlanResponseService.From(plan, meals, items));
    }

    [HttpGet("recipe-candidates")]
    [HttpGet("recipe-candidates/{recipeId:int}")]
    public async Task<IActionResult> GetCandidates(CancellationToken cancellationToken, int? recipeId = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
            return Unauthorized();

        var settings = await context.NutritionSettings.AsNoTracking()
            .SingleOrDefaultAsync(settings => settings.UserId == userId, cancellationToken);
        if (settings == null)
            return Conflict("Сначала сохраните настройки питания.");

        if (recipeId == null)
            return Ok(await recipePlanning.GetCandidatesAsync(settings, cancellationToken));

        var recipe = await recipePlanning.GetCandidateAsync(recipeId.Value, settings, cancellationToken);
        return recipe == null ? NotFound() : Ok(new
        {
            recipe.RecipeId, recipe.Name, recipe.PortionGrams, recipe.NutritionPerPortion,
            recipe.Ingredients, recipe.CookingMethod
        });
    }
}
