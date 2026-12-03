using FitGy.DTOs;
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

        query = query.OrderBy(r => r.Name).ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);

        var recepts = await ProjectRecepts(query).ToListAsync();

        return Ok(recepts);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetReceptById(int id)
    {
        var query = _context.Recepts
            .AsNoTracking()
            .Where(r => r.Id == id);

        var recept = await ProjectRecepts(query).FirstOrDefaultAsync();

        if (recept == null)
            return NotFound("Рецепт не найден");

        return Ok(recept);
    }

    private IQueryable<ReceptResponse> ProjectRecepts(IQueryable<Recept> query) =>
        query
            .Select(r => new ReceptResponse
            {
                Id = r.Id,
                Name = r.Name,
                Description = r.Description,
                CookingMethod = r.CookingMethod,
                CookingTimeMinutes = r.CookingTimeMinutes,
                Calories = r.Calories,
                Proteins = r.Proteins,
                Fats = r.Fats,
                Carbohydrates = r.Carbohydrates,
                Ingredients = _context.RecipeIngredients.Where(i => i.ReceptId == r.Id)
                    .OrderBy(i => i.Id)
                    .Select(i => new RecipeIngredientResponse
                    {
                        Id = i.Id,
                        Name = i.Name,
                        Quantity = i.Quantity,
                        Unit = i.Unit,
                        ProductFoodId = i.ProductFoodId,
                        ProductName = _context.ProductFoods.Where(product => product.Id == i.ProductFoodId)
                            .Select(product => product.Name).FirstOrDefault(),
                        QuantityMax = i.QuantityMax
                    })
                    .ToList(),
                SourceCategory = r.SourceCategory,
                Servings = r.Servings
            });

    private static string? ValidateRecipe(UpdateReceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) return "Укажите название рецепта";
        if (string.IsNullOrWhiteSpace(request.Description)) return "Укажите описание рецепта";
        if (string.IsNullOrWhiteSpace(request.CookingMethod)) return "Укажите способ приготовления";
        if (request.CookingTimeMinutes <= 0) return "Время приготовления должно быть больше нуля";
        if (request.Calories < 0 || request.Proteins < 0 || request.Fats < 0 || request.Carbohydrates < 0)
            return "Пищевая ценность не может быть отрицательной";
        return null;
    }

    private async Task<Dictionary<int, string>?> FindIngredientProducts(List<RecipeIngredientRequest> ingredients)
    {
        var ids = ingredients.Where(i => i.ProductFoodId.HasValue)
            .Select(i => i.ProductFoodId!.Value).Distinct().ToArray();
        if (ids.Length == 0) return [];
        var products = await _context.ProductFoods.Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name);
        return ids.Length == products.Count ? products : null;
    }

    private static bool InvalidIngredients(List<RecipeIngredientRequest> ingredients) =>
        ingredients.Any(i => i == null || string.IsNullOrWhiteSpace(i.Name) || i.Quantity is <= 0 ||
            i.QuantityMax.HasValue && (i.Quantity == null || i.QuantityMax < i.Quantity));

    private static List<RecipeIngredient> BuildIngredients(int recipeId, List<RecipeIngredientRequest> ingredients) =>
        ingredients.Select(i => new RecipeIngredient
        {
            ReceptId = recipeId, Name = i.Name.Trim(), Quantity = i.Quantity, QuantityMax = i.QuantityMax,
            Unit = i.Unit, ProductFoodId = i.ProductFoodId
        }).ToList();

    private static void ApplyRecipe(Recept recipe, UpdateReceptRequest request)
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

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateRecept(int id, [FromBody] UpdateReceptRequest request)
    {
        var error = ValidateRecipe(request);

        if (error != null)
        {
            return BadRequest(error);
        }
        var recept = await _context.Recepts.FirstOrDefaultAsync(r => r.Id == id);
        if (recept == null) return NotFound("Рецепт не найден");

        var storedIngredients = await _context.RecipeIngredients.Where(i => i.ReceptId == id).ToListAsync();
        var ingredientsCount = storedIngredients.Count;
        var ingredients = request.Ingredients;

        if (ingredients != null)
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
