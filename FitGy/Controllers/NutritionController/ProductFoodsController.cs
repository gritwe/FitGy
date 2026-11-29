using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using FitGy.Models.Nutrition;

namespace FitGy.Controllers;

[ApiController]
[Route("api/product-foods")]
public class ProductFoodsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public ProductFoodsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetProductFoods([FromQuery] string? search = null,
        [FromQuery] string? category = null)
    {
        var query = _context.ProductFoods.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(product => product.Category == category);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(product => product.Name.ToLower().Contains(term)).OrderBy(product => product.Name).Take(100);
        }
        var products = await query.OrderBy(product => product.Name).ToListAsync();
        return Ok(products);
    }



    [HttpGet("suggestions")]
    public async Task<IActionResult> GetSuggestions(
        [FromQuery] string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
                return Ok(Array.Empty<object>());

            var term = search.Trim().ToLowerInvariant();

            if (term.Length < 2)
                return Ok(Array.Empty<object>());

            var products = await _context.ProductFoods
                .AsNoTracking()
                .Where(p => p.Name.ToLower().Contains(term))
                .OrderBy(p => p.Name)
                .Take(15)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Category
                })
                .ToListAsync();

            return Ok(products);
        }


    [HttpGet("categories")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetCategories(CancellationToken cancellationToken) =>
        Ok(await _context.ProductFoods.AsNoTracking().Select(product => product.Category)
            .Distinct().OrderBy(category => category).ToArrayAsync(cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProductFoodById(int id)
    {
        var product = await _context.ProductFoods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
        {
            return NotFound("Продукт питания не найден");
        }

        return Ok(product);
    }

    public record CreateProductFoodRequest(
        string Name,
        string Category,
        decimal Calories,
        decimal Proteins,
        decimal Fats,
        decimal Carbohydrates
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateProductFood(
        [FromBody] CreateProductFoodRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название продукта");
        }

        if (string.IsNullOrWhiteSpace(request.Category))
        {
            return BadRequest("Укажите категорию продукта");
        }

        if (request.Calories < 0 ||
            request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Пищевая ценность не может быть отрицательной");
        }

        var product = new ProductFood
        {
            Name = request.Name,
            Category = request.Category,
            Calories = request.Calories,
            Proteins = request.Proteins,
            Fats = request.Fats,
            Carbohydrates = request.Carbohydrates
        };

        _context.ProductFoods.Add(product);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetProductFoodById),
            new { id = product.Id },
            product);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateProductFood(
        int id,
        [FromBody] CreateProductFoodRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название продукта");
        }

        if (string.IsNullOrWhiteSpace(request.Category))
        {
            return BadRequest("Укажите категорию продукта");
        }

        if (request.Calories < 0 ||
            request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Пищевая ценность не может быть отрицательной");
        }

        var product = await _context.ProductFoods
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
        {
            return NotFound("Продукт питания не найден");
        }

        product.Name = request.Name;
        product.Category = request.Category;
        product.Calories = request.Calories;
        product.Proteins = request.Proteins;
        product.Fats = request.Fats;
        product.Carbohydrates = request.Carbohydrates;

        await _context.SaveChangesAsync();

        return Ok(product);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteProductFood(int id)
    {
        var product = await _context.ProductFoods
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
        {
            return NotFound("Продукт питания не найден");
        }

        bool isUsed = await _context.MealItems
            .AnyAsync(i => i.ProductFoodId == id);

        if (isUsed)
        {
            return Conflict("Нельзя удалить продукт, который используется в приёмах пищи");
        }

        if (await _context.RecipeIngredients.AnyAsync(i => i.ProductFoodId == id))
        {
            return Conflict("Продукт используется в составе рецепта");
        }

        if (await _context.NutritionSettings.AnyAsync(settings =>
            settings.ExcludedProductIds.Contains(id) ||
            settings.PreferredProductIds.Contains(id)))
                {
                    return Conflict("Продукт используется в настройках питания пользователя.");
                }

        _context.ProductFoods.Remove(product);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return Conflict("Продукт используется в справочнике, правилах импорта или сохранённых запасах.");
        }

        return NoContent();
    }

}
