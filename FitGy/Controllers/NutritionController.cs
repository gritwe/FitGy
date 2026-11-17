using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/nutrition")]
public class NutritionController(FitGyDbContext context, RecipePlanningService planning,
    MealSnapshotHydrator hydrator) : ControllerBase
{
    public record PortionRequest([Range(0.01, 100)] decimal Portions);
    public record RecipeRequest(int? RecipeId, [Range(0.01, 100)] decimal Portions = 1);
    public record IngredientRequest(int ProductId, [Range(0.001, 100000)] decimal GramsPerPortion);
    public record IngredientsRequest([Required, MinLength(1), MaxLength(100)] IngredientRequest[] Ingredients);
    public record StatusRequest([Required] string Status);
    public record PantryProduct(int ProductId, [Range(0, 1000000)] decimal? Grams);
    public record PantryRequest([Required, MaxLength(200)] PantryProduct[] Products,
        [Range(0, 5)] int MaxMissing = 1, string? MealType = null);

    [HttpPut("items/{id:int}/portions")]
    public Task<IActionResult> SetPortions(int id, PortionRequest request, CancellationToken ct) =>
        EditItem(id, async item =>
        {
            await hydrator.Hydrate(item, ct);
            item.Quantity = request.Portions;
            return Ok();
        }, ct);

    [HttpPut("items/{id:int}/ingredients")]
    public Task<IActionResult> SetIngredients(int id, IngredientsRequest request, CancellationToken ct) =>
        EditItem(id, async item =>
        {
            if (item.ReceptId == null)
                return Conflict("Редактирование состава доступно для блюда.");

            var settings = await Settings(ct);
            if (settings == null)
                return Conflict("Сначала сохраните настройки питания.");

            var candidates = await planning.GetCandidatesAsync(settings, ct);
            var allowed = candidates.SelectMany(recipe => recipe.Ingredients).Select(i => i.ProductId).ToHashSet();
            var ids = request.Ingredients.Select(i => i.ProductId).Distinct().ToArray();
            if (ids.Any(id => !allowed.Contains(id)))
                return Conflict("Некоторые продукты не прошли проверку для ваших текущих ограничений.");

            var products = await context.ProductFoods.AsNoTracking().Where(product => ids.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, ct);
            if (products.Count != ids.Length)
                return BadRequest("Некоторые продукты не найдены.");

            var ingredients = request.Ingredients.GroupBy(i => i.ProductId)
                .Select(group => new PlanningIngredient(group.Key, products[group.Key].Name,
                    group.Sum(i => i.GramsPerPortion),
                    new NutritionValues(products[group.Key].Calories, products[group.Key].Proteins,
                        products[group.Key].Fats, products[group.Key].Carbohydrates))).ToArray();
            var values = ingredients.Select(i =>
            {
                var product = products[i.ProductId];
                return MealPlanBuilder.Scale(new(product.Calories, product.Proteins, product.Fats,
                    product.Carbohydrates), i.GramsPerPortion / 100);
            });
            var total = MealSnapshotService.Sum(values)!;
            item.PlannedIngredientsJson = JsonSerializer.Serialize(ingredients);
            item.GramsPerPortion = ingredients.Sum(i => i.GramsPerPortion);
            item.CaloriesPerPortion = total.Calories;
            item.ProteinsPerPortion = total.Proteins;
            item.FatsPerPortion = total.Fats;
            item.CarbohydratesPerPortion = total.Carbohydrates;
            item.PlannedRecipeName ??= (await context.Recepts.AsNoTracking()
                .SingleAsync(recipe => recipe.Id == item.ReceptId, ct)).Name;
            item.PlannedCookingMethod = "Пользовательский состав. Подготовьте ингредиенты по указанным навескам и используйте подходящий способ приготовления.";
            return Ok();
        }, ct);

    [HttpPost("items/{id:int}/replace")]
    public Task<IActionResult> Replace(int id, RecipeRequest request, CancellationToken ct) =>
        EditItem(id, async item =>
        {
            var settings = await Settings(ct);
            if (settings == null)
                return Conflict("Сначала сохраните настройки питания.");

            var candidates = (await planning.GetCandidatesAsync(settings, ct))
                .Where(recipe => recipe.MealTypes.Contains(item.Meal.MealType)).ToArray();
            PlanningRecipe? replacement;
            var portions = request.Portions;
            if (request.RecipeId is int recipeId)
            {
                replacement = candidates.SingleOrDefault(recipe => recipe.RecipeId == recipeId);
            }
            else
            {
                await hydrator.Hydrate(item, ct);
                var daily = new NutritionValues(settings.DailyCalories, settings.Proteins,
                    settings.Fats, settings.Carbohydrates);
                var target = MealSnapshotService.Nutrition(item) ?? MealPlanBuilder.Scale(daily, 0.25m);
                var currentRole = candidates.FirstOrDefault(recipe =>
                    recipe.RecipeId == item.ReceptId || (item.ProductFoodId != null && recipe.ProductId == item.ProductFoodId))
                    ?.MealRole ?? "main";
                var best = candidates.Where(recipe => recipe.MealRole == currentRole &&
                    recipe.RecipeId != item.ReceptId &&
                    (item.ProductFoodId == null || recipe.ProductId != item.ProductFoodId))
                    .SelectMany(recipe => Enumerable.Range(2, 7).Select(step => new
                    {
                        Recipe = recipe,
                        Portions = step / 4m,
                        Score = MealPlanBuilder.Distance(
                            MealPlanBuilder.Scale(recipe.NutritionPerPortion, step / 4m), target, daily)
                    }))
                    .OrderBy(option => option.Score).ThenBy(option => option.Recipe.RecipeId)
                    .ThenBy(option => option.Portions).FirstOrDefault();
                replacement = best?.Recipe;
                portions = best?.Portions ?? 1m;
            }

            if (replacement == null)
                return Conflict("Нет подходящей замены для этого приёма пищи.");

            MealSnapshotService.Apply(item, replacement, portions);
            return Ok();
        }, ct);

    [HttpPost("meals/{mealId:int}/items")]
    public Task<IActionResult> Add(int mealId, RecipeRequest request, CancellationToken ct) =>
        EditMeal(mealId, async meal =>
        {
            var settings = await Settings(ct);
            if (settings == null)
                return Conflict("Сначала сохраните настройки питания.");

            var candidate = (await planning.GetCandidatesAsync(settings, ct))
                .SingleOrDefault(recipe => recipe.RecipeId == request.RecipeId && recipe.MealTypes.Contains(meal.MealType));
            if (candidate == null)
                return Conflict("Рецепт не подходит для этого приёма пищи или ваших ограничений.");

            var item = new MealItem { Meal = meal };
            MealSnapshotService.Apply(item, candidate, request.Portions);
            context.MealItems.Add(item);
            return Ok();
        }, ct);

    [HttpDelete("items/{id:int}")]
    public Task<IActionResult> Delete(int id, CancellationToken ct) =>
        EditItem(id, item =>
        {
            context.MealItems.Remove(item);
            return Task.FromResult<IActionResult>(NoContent());
        }, ct);

    [HttpPut("meals/{mealId:int}/status")]
    public Task<IActionResult> SetStatus(int mealId, StatusRequest request, CancellationToken ct)
    {
        if (request.Status is not ("planned" or "eaten" or "skipped"))
            return Task.FromResult<IActionResult>(BadRequest("Допустимые отметки: planned, eaten, skipped."));

        return EditMeal(mealId, meal =>
        {
            if (meal.ConsumptionStatus != request.Status)
            {
                meal.ConsumptionStatus = request.Status;
                meal.MarkedAtUtc = request.Status == "planned" ? null : DateTime.UtcNow;
            }
            return Task.FromResult<IActionResult>(Ok());
        }, ct);
    }

    [HttpGet("plans/{id:int}/shopping-list")]
    public async Task<IActionResult> Shopping(int id, CancellationToken ct)
    {
        var loaded = await LoadPlan(id, ct);
        return loaded == null ? NotFound() : Ok(NutritionReportService.Shopping(loaded.Value.Items));
    }

    [HttpGet("plans/{id:int}/shopping-list.csv")]
    public async Task<IActionResult> DownloadShopping(int id, CancellationToken ct)
    {
        var loaded = await LoadPlan(id, ct);
        if (loaded == null)
            return NotFound();

        var report = NutritionReportService.Shopping(loaded.Value.Items);
        if (report.UnresolvedItemIds.Count > 0)
            return Conflict(new { message = "У некоторых старых блюд не определён состав.", report.UnresolvedItemIds });

        var csv = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(NutritionReportService.Csv(report))).ToArray();
        return File(csv, "text/csv; charset=utf-8", $"fitgy-shopping-{id}.csv");
    }

    [HttpGet("plans/{id:int}/statistics")]
    public async Task<IActionResult> Statistics(int id, CancellationToken ct)
    {
        var loaded = await LoadPlan(id, ct);
        return loaded == null ? NotFound() :
            Ok(NutritionReportService.Statistics(loaded.Value.Meals, loaded.Value.Items));
    }

    [HttpPost("pantry-search")]
    public async Task<IActionResult> Pantry(PantryRequest request, CancellationToken ct)
    {
        var settings = await Settings(ct);
        if (settings == null)
            return Conflict("Сначала сохраните настройки питания.");

        if (request.Products.Select(p => p.ProductId).Distinct().Count() != request.Products.Length)
            return BadRequest("Объедините повторяющиеся продукты.");
        if (request.MealType != null && !RecipePlanningService.IsMealType(request.MealType))
            return BadRequest("Неизвестный тип приёма пищи.");

        var pantry = request.Products.ToDictionary(p => p.ProductId, p => p.Grams);
        if (await context.ProductFoods.CountAsync(p => pantry.Keys.Contains(p.Id), ct) != pantry.Count)
            return BadRequest("Некоторые продукты не найдены.");
        var candidates = await planning.GetCandidatesAsync(settings, ct);
        var filtered = candidates.Where(recipe => request.MealType == null || recipe.MealTypes.Contains(request.MealType)).ToArray();
        return Ok(PantrySearchService.Search(filtered, pantry, request.MaxMissing, settings.DailyCalories / 4m));
    }

    private Task<NutritionSettings?> Settings(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return context.NutritionSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId, ct);
    }

    private async Task<IActionResult> EditItem(int id, Func<MealItem, Task<IActionResult>> change, CancellationToken ct)
    {
        var mealId = await context.MealItems.AsNoTracking().VisibleTo(User)
            .Where(item => item.Id == id).Select(item => (int?)item.MealId).SingleOrDefaultAsync(ct);
        if (mealId == null)
            return NotFound();
        return await EditMeal(mealId.Value, async meal =>
        {
            var item = await context.MealItems.SingleOrDefaultAsync(item => item.Id == id && item.MealId == meal.Id, ct);
            return item == null ? NotFound() : await change(item);
        }, ct);
    }

    private async Task<IActionResult> EditMeal(int id, Func<Meal, Task<IActionResult>> change, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(180942312, {id})", ct);
        var meal = await context.Meals.VisibleTo(User).SingleOrDefaultAsync(meal => meal.Id == id, ct);
        if (meal == null)
            return NotFound();

        var result = await change(meal);
        if (result is not StatusCodeResult { StatusCode: >= 200 and < 300 } &&
            result is not ObjectResult { StatusCode: >= 200 and < 300 })
            return result;
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<(List<Meal> Meals, List<MealItem> Items)?> LoadPlan(int id, CancellationToken ct)
    {
        if (!await context.MealPlans.AsNoTracking().VisibleTo(User).AnyAsync(plan => plan.Id == id, ct))
            return null;

        var meals = await context.Meals.AsNoTracking().Where(meal => meal.MealPlanId == id).ToListAsync(ct);
        var items = await context.MealItems.AsNoTracking().Where(item => item.Meal.MealPlanId == id)
            .Include(item => item.ProductFood).ToListAsync(ct);
        foreach (var item in items)
            await hydrator.Hydrate(item, ct);
        return (meals, items);
    }

}
