
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Services;
using System.ComponentModel.DataAnnotations;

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
                r.Ingredients
                    .OrderBy(i => i.SortOrder)
                    .Select(i => new RecipeIngredientResponse(
                        i.Id,
                        i.OriginalName,
                        i.Quantity,
                        i.Unit,
                        i.SortOrder,
                        i.ProductFoodId,
                        i.ProductFood != null
                            ? i.ProductFood.Name
                            : null,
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
                r.Ingredients
                    .OrderBy(i => i.SortOrder)
                    .Select(i => new RecipeIngredientResponse(
                        i.Id,
                        i.OriginalName,
                        i.Quantity,
                        i.Unit,
                        i.SortOrder,
                        i.ProductFoodId,
                        i.ProductFood != null
                            ? i.ProductFood.Name
                            : null,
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



    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateRecept(
        [FromBody] CreateReceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Укажите название рецепта");

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest("Укажите описание рецепта");

        if (string.IsNullOrWhiteSpace(request.CookingMethod))
            return BadRequest("Укажите способ приготовления");

        if (request.CookingTimeMinutes <= 0)
            return BadRequest("Время приготовления должно быть больше нуля");

        if (request.Calories < 0 ||
            request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Пищевая ценность не может быть отрицательной");
        }

        var ingredients = request.Ingredients ?? new();

        if (ingredients.Any(i =>
            string.IsNullOrWhiteSpace(i.OriginalName) ||
            i.Quantity is <= 0 || (i.QuantityMax.HasValue && (i.Quantity == null || i.QuantityMax < i.Quantity))))
        {
            return BadRequest("Проверьте названия и количество ингредиентов");
        }

        var productIds = ingredients
            .Where(i => i.ProductFoodId.HasValue)
            .Select(i => i.ProductFoodId!.Value)
            .Distinct()
            .ToList();

        var productNames = await _context.ProductFoods
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.Name);

        if (productIds.Count != productNames.Count)
            return BadRequest("Один или несколько продуктов не найдены");

        var recept = new Recept
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            CookingMethod = request.CookingMethod,
            CookingTimeMinutes = request.CookingTimeMinutes,
            Calories = request.Calories,
            Proteins = request.Proteins,
            Fats = request.Fats,
            Carbohydrates = request.Carbohydrates,
            SourceCategory = request.SourceCategory,
            Servings = request.Servings,

            Ingredients = ingredients.Select((i, index) =>
                new RecipeIngredient
                {
                    OriginalName = i.OriginalName.Trim(),
                    Quantity = i.Quantity,
                    QuantityMax = i.QuantityMax,
                    Unit = i.Unit,
                    ProductFoodId = i.ProductFoodId,
                    SortOrder = index + 1
                }).ToList()
        };

        _context.Recepts.Add(recept);

        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetReceptById), new { id = recept.Id }, new ReceptResponse(
            recept.Id, recept.Name, recept.Description, recept.CookingMethod,
            recept.CookingTimeMinutes, recept.Calories, recept.Proteins, recept.Fats, recept.Carbohydrates,
            recept.Ingredients.Select(i => new RecipeIngredientResponse(
                i.Id, i.OriginalName, i.Quantity, i.Unit, i.SortOrder, i.ProductFoodId,
                i.ProductFoodId is int productId ? productNames.GetValueOrDefault(productId) : null,
                i.QuantityMax)).ToList(), recept.SourceCategory, recept.Servings));
    }



    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateRecept(
        int id,
        [FromBody] CreateReceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Укажите название рецепта");

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest("Укажите описание рецепта");

        if (string.IsNullOrWhiteSpace(request.CookingMethod))
            return BadRequest("Укажите способ приготовления");

        if (request.CookingTimeMinutes <= 0)
            return BadRequest("Время приготовления должно быть больше нуля");

        if (request.Calories < 0 ||
            request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Пищевая ценность не может быть отрицательной");
        }

        var recept = await _context.Recepts
            .Include(r => r.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recept == null)
            return NotFound("Рецепт не найден");

        var ingredients = request.Ingredients ?? new();

        if (ingredients.Any(i =>
            string.IsNullOrWhiteSpace(i.OriginalName) ||
            i.Quantity is <= 0 || (i.QuantityMax.HasValue && (i.Quantity == null || i.QuantityMax < i.Quantity))))
        {
            return BadRequest("Проверьте названия и количество ингредиентов");
        }

        var productIds = ingredients
            .Where(i => i.ProductFoodId.HasValue)
            .Select(i => i.ProductFoodId!.Value)
            .Distinct()
            .ToList();

        var existingProductIds = await _context.ProductFoods
            .Where(p => productIds.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync();

        if (productIds.Except(existingProductIds).Any())
            return BadRequest("Один или несколько продуктов не найдены");

        recept.Name = request.Name.Trim();
        recept.Description = request.Description;
        recept.CookingMethod = request.CookingMethod;
        recept.CookingTimeMinutes = request.CookingTimeMinutes;

        recept.Calories = request.Calories;
        recept.Proteins = request.Proteins;
        recept.Fats = request.Fats;
        recept.Carbohydrates = request.Carbohydrates;
        recept.SourceCategory = request.SourceCategory ?? recept.SourceCategory;
        recept.Servings = request.Servings ?? recept.Servings;

        if (request.Ingredients is not null)
        {
            _context.RecipeIngredients.RemoveRange(recept.Ingredients);

            recept.Ingredients = ingredients.Select((i, index) =>
                new RecipeIngredient
                {
                    OriginalName = i.OriginalName.Trim(),
                    Quantity = i.Quantity,
                    QuantityMax = i.QuantityMax,
                    Unit = i.Unit,
                    ProductFoodId = i.ProductFoodId,
                    SortOrder = index + 1
                }).ToList();
        }

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Рецепт успешно обновлён",
            recept.Id,
            recept.Name,
            IngredientsCount = recept.Ingredients.Count
        });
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
    int SortOrder,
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
