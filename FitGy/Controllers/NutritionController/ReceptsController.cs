using FitGy.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Services;
using System.ComponentModel.DataAnnotations;
using FitGy.Models.Nutrition;

namespace FitGy.Controllers;

[ApiController]
[Route("api/recepts")]
public class ReceptsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly RecipeNutritionService _nutritionService;

    public ReceptsController(
        FitGyDbContext context,
        RecipeNutritionService nutritionService)
    {
        _context = context;
        _nutritionService = nutritionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetRecepts(
        [FromQuery] string? search = null,
        [FromQuery, Range(1, 100_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 30)
    {
        var query = _context.Recepts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var name = search.Trim().ToLowerInvariant();
            query = query.Where(r => r.Name.ToLower().Contains(name));
        }

        var recepts = await query.OrderBy(r => r.Name).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ReceptResponse(
                r.Id,
                r.Name,
                r.Description,
                r.CookingMethod,
                r.CookingTimeMinutes,
                r.Calories,
                r.Proteins,
                r.Fats,
                r.Carbohydrates,
                _context.RecipeIngredients.Where(i => i.ReceptId == r.Id)
                    .OrderBy(i => i.Id)
                    .Select(i => new RecipeIngredientResponse(
                        i.Id,
                        i.Name,
                        i.Quantity,
                        i.Unit,
                        i.ProductFoodId,
                        _context.ProductFoods.Where(product => product.Id == i.ProductFoodId)
                            .Select(product => product.Name).FirstOrDefault(),
                        i.QuantityMax
                    ))
                    .ToList(),
                r.SourceCategory, r.Servings
            ))
            .ToListAsync();

        return Ok(recepts);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetReceptById(int id)
    {
        var recept = await _context.Recepts
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new ReceptResponse(
                r.Id,
                r.Name,
                r.Description,
                r.CookingMethod,
                r.CookingTimeMinutes,
                r.Calories,
                r.Proteins,
                r.Fats,
                r.Carbohydrates,
                _context.RecipeIngredients.Where(i => i.ReceptId == r.Id)
                    .OrderBy(i => i.Id)
                    .Select(i => new RecipeIngredientResponse(
                        i.Id,
                        i.Name,
                        i.Quantity,
                        i.Unit,
                        i.ProductFoodId,
                        _context.ProductFoods.Where(product => product.Id == i.ProductFoodId)
                            .Select(product => product.Name).FirstOrDefault(),
                        i.QuantityMax
                    ))
                    .ToList(),
                r.SourceCategory, r.Servings
            ))
            .FirstOrDefaultAsync();

        if (recept == null)
            return NotFound("Рецепт не найден");

        return Ok(recept);
    }

    public record CreateRecipeIngredientRequest(
        string OriginalName,
        decimal? Quantity,
        string? Unit,
        int? ProductFoodId,
        decimal? QuantityMax = null
    );

    public record CreateReceptRequest(
        string Name,
        string Description,
        string CookingMethod,
        int CookingTimeMinutes,
        decimal Calories,
        decimal Proteins,
        decimal Fats,
        decimal Carbohydrates,
        List<CreateRecipeIngredientRequest>? Ingredients,
        string? SourceCategory = null,
        [Range(1, 1000)] int? Servings = null
    );

    private static string? ValidateRecipe(CreateReceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "Укажите название рецепта";
        if (string.IsNullOrWhiteSpace(request.Description)) return "Укажите описание рецепта";
        if (string.IsNullOrWhiteSpace(request.CookingMethod)) return "Укажите способ приготовления";
        if (request.CookingTimeMinutes <= 0) return "Время приготовления должно быть больше нуля";
        if (request.Calories < 0 || request.Proteins < 0 || request.Fats < 0 || request.Carbohydrates < 0)
            return "Пищевая ценность не может быть отрицательной";
        return null;
    }

    private async Task<Dictionary<int, string>?> FindIngredientProducts(List<CreateRecipeIngredientRequest> ingredients)
    {
        var ids = ingredients.Where(i => i.ProductFoodId.HasValue)
            .Select(i => i.ProductFoodId!.Value).Distinct().ToArray();
        if (ids.Length == 0) return [];
        var products = await _context.ProductFoods.Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name);
        return ids.Length == products.Count ? products : null;
    }

    private static bool InvalidIngredients(List<CreateRecipeIngredientRequest> ingredients) =>
        ingredients.Any(i => i == null || string.IsNullOrWhiteSpace(i.OriginalName) || i.Quantity is <= 0 ||
            i.QuantityMax.HasValue && (i.Quantity == null || i.QuantityMax < i.Quantity));

    private static List<RecipeIngredient> BuildIngredients(int recipeId, List<CreateRecipeIngredientRequest> ingredients) =>
        ingredients.Select(i => new RecipeIngredient
        {
            ReceptId = recipeId, Name = i.OriginalName.Trim(), Quantity = i.Quantity, QuantityMax = i.QuantityMax,
            Unit = i.Unit, ProductFoodId = i.ProductFoodId
        }).ToList();

    private static void ApplyRecipe(Recept recipe, CreateReceptRequest request)
    {
        recipe.Name = request.Name.Trim();
        recipe.Description = request.Description;
        recipe.CookingMethod = request.CookingMethod;
        recipe.CookingTimeMinutes = request.CookingTimeMinutes;
        recipe.Calories = request.Calories;
        recipe.Proteins = request.Proteins;
        recipe.Fats = request.Fats;
        recipe.Carbohydrates = request.Carbohydrates;
        recipe.SourceCategory = request.SourceCategory ?? recipe.SourceCategory;
        recipe.Servings = request.Servings ?? recipe.Servings;
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateRecept([FromBody] CreateReceptRequest request)
    {
        if (ValidateRecipe(request) is { } error) return BadRequest(error);
        var ingredients = request.Ingredients ?? [];
        if (InvalidIngredients(ingredients)) return BadRequest("Проверьте названия и количество ингредиентов");
        var products = await FindIngredientProducts(ingredients);
        if (products == null) return BadRequest("Один или несколько продуктов не найдены");

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var recept = new Recept();
        ApplyRecipe(recept, request);
        _context.Recepts.Add(recept);
        await _context.SaveChangesAsync();

        var ingredientRows = BuildIngredients(recept.Id, ingredients);
        _context.RecipeIngredients.AddRange(ingredientRows);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return CreatedAtAction(nameof(GetReceptById), new { id = recept.Id }, new ReceptResponse(
            recept.Id, recept.Name, recept.Description, recept.CookingMethod,
            recept.CookingTimeMinutes, recept.Calories, recept.Proteins, recept.Fats, recept.Carbohydrates,
            ingredientRows.Select(i => new RecipeIngredientResponse(
                i.Id, i.Name, i.Quantity, i.Unit, i.ProductFoodId,
                i.ProductFoodId is int productId ? products.GetValueOrDefault(productId) : null,
                i.QuantityMax)).ToList(), recept.SourceCategory, recept.Servings));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateRecept(int id, [FromBody] CreateReceptRequest request)
    {
        if (ValidateRecipe(request) is { } error) return BadRequest(error);
        var recept = await _context.Recepts.FirstOrDefaultAsync(r => r.Id == id);
        if (recept == null) return NotFound("Рецепт не найден");

        var storedIngredients = await _context.RecipeIngredients.Where(i => i.ReceptId == id).ToListAsync();
        var ingredientsCount = storedIngredients.Count;
        if (request.Ingredients is { } ingredients)
        {
            if (InvalidIngredients(ingredients)) return BadRequest("Проверьте названия и количество ингредиентов");
            if (await FindIngredientProducts(ingredients) == null)
                return BadRequest("Один или несколько продуктов не найдены");
            _context.RecipeIngredients.RemoveRange(storedIngredients);
            _context.RecipeIngredients.AddRange(BuildIngredients(id, ingredients));
            ingredientsCount = ingredients.Count;
        }

        ApplyRecipe(recept, request);
        await _context.SaveChangesAsync();
        return Ok(new { message = "Рецепт успешно обновлён", recept.Id, recept.Name, IngredientsCount = ingredientsCount });
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteRecept(int id)
    {
        var recept = await _context.Recepts
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recept == null)
        {
            return NotFound("Рецепт не найден");
        }

        if (await _context.MealItems.AnyAsync(i => i.ReceptId == id))
        {
            return Conflict("Рецепт используется в приёме пищи");
        }

        _context.Recepts.Remove(recept);

        await _context.SaveChangesAsync();

        return NoContent();
    }

    public record RecipeIngredientResponse(
    int Id,
    string OriginalName,
    decimal? Quantity,
    string? Unit,
    int? ProductFoodId,
    string? ProductName,
    decimal? QuantityMax
);

    public record ReceptResponse(
        int Id,
        string Name,
        string Description,
        string CookingMethod,
        int CookingTimeMinutes,
        decimal Calories,
        decimal Proteins,
        decimal Fats,
        decimal Carbohydrates,
        List<RecipeIngredientResponse> Ingredients,
        string? SourceCategory,
        int? Servings
    );

    [HttpGet("{id:int}/nutrition")]
    public async Task<IActionResult> GetRecipeNutrition(
    int id,
    CancellationToken cancellationToken)
    {
        var result = await _nutritionService.CalculateAsync(
            id,
            cancellationToken);

        if (result == null)
            return NotFound("Рецепт не найден");

        return Ok(result);
    }
}
