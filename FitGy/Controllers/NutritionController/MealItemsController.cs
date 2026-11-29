using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Models.Nutrition;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/meal-items")]
public class MealItemsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public MealItemsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetMealItems()
    {
        var mealItems = await _context.MealItems
            .VisibleTo(_context.Meals.VisibleTo(_context.MealPlans, User))
            .AsNoTracking()
            .OrderBy(i => i.MealId)
            .ThenBy(i => i.Id)
            .ToListAsync();

        return Ok(mealItems);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetMealItemById(int id)
    {
        var mealItem = await _context.MealItems
            .VisibleTo(_context.Meals.VisibleTo(_context.MealPlans, User))
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id);

        if (mealItem == null)
        {
            return NotFound("Продукт приёма пищи не найден");
        }

        return Ok(mealItem);
    }

    public record CreateMealItemRequest(
        decimal Quantity,
        int MealId,
        int? ProductFoodId,
        int? ReceptId = null
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateMealItem(
        [FromBody] CreateMealItemRequest request)
    {
        if (request.Quantity <= 0)
        {
            return BadRequest("Количество продукта должно быть больше нуля");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.LockMealAsync(request.MealId);
        var status = await MealStatusAsync(request.MealId);
        if (status == null)
        {
            return BadRequest("Указанный приём пищи не существует");
        }
        if (status != "planned") return Conflict(MealAccess.MarkedMealMessage);

        if (request.ProductFoodId.HasValue == request.ReceptId.HasValue)
        {
            return BadRequest("Укажите либо продукт, либо рецепт");
        }

        if (request.ProductFoodId is int productId &&
            !await _context.ProductFoods.AnyAsync(p => p.Id == productId))
        {
            return BadRequest("Продукт питания не найден");
        }

        if (request.ReceptId is int receptId &&
            !await _context.Recepts.AnyAsync(r => r.Id == receptId))
        {
            return BadRequest("Рецепт не найден");
        }

        var mealItem = new MealItem
        {
            Quantity = request.Quantity,
            MealId = request.MealId,
            ProductFoodId = request.ProductFoodId,
            ReceptId = request.ReceptId
        };

        _context.MealItems.Add(mealItem);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return CreatedAtAction(
            nameof(GetMealItemById),
            new { id = mealItem.Id },
            mealItem);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMealItem(
        int id,
        [FromBody] CreateMealItemRequest request)
    {
        if (request.Quantity <= 0)
        {
            return BadRequest("Количество продукта должно быть больше нуля");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var mealItem = await _context.MealItems
            .VisibleTo(_context.Meals.VisibleTo(_context.MealPlans, User))
            .FirstOrDefaultAsync(i => i.Id == id);

        if (mealItem == null)
        {
            return NotFound("Продукт приёма пищи не найден");
        }

        var parentId = mealItem.MealId;
        foreach (var mealId in new[] { parentId, request.MealId }.Distinct().Order())
            await _context.LockMealAsync(mealId);
        await _context.Entry(mealItem).ReloadAsync();
        if (_context.Entry(mealItem).State == EntityState.Detached) return NotFound();
        if (mealItem.MealId != parentId) return Conflict("Приём пищи изменился. Обновите данные.");
        var oldStatus = await MealStatusAsync(mealItem.MealId);
        var newStatus = await MealStatusAsync(request.MealId);
        if (oldStatus == null || newStatus == null)
        {
            return BadRequest("Указанный приём пищи не существует");
        }
        if (oldStatus != "planned" || newStatus != "planned") return Conflict(MealAccess.MarkedMealMessage);

        if (request.ProductFoodId.HasValue == request.ReceptId.HasValue)
        {
            return BadRequest("Укажите либо продукт, либо рецепт");
        }

        if (request.ProductFoodId is int productId &&
            !await _context.ProductFoods.AnyAsync(p => p.Id == productId))
        {
            return BadRequest("Продукт питания не найден");
        }

        if (request.ReceptId is int receptId &&
            !await _context.Recepts.AnyAsync(r => r.Id == receptId))
        {
            return BadRequest("Рецепт не найден");
        }

        if (mealItem.ReceptId != request.ReceptId || mealItem.ProductFoodId != request.ProductFoodId)
        {
            mealItem.PlannedRecipeName = null;
            mealItem.PlannedCookingMethod = null;
            await _context.MealItemIngredients.Where(ingredient => ingredient.MealItemId == mealItem.Id)
                .ExecuteDeleteAsync();
            mealItem.GramsPerPortion = null;
            mealItem.CaloriesPerPortion = null;
            mealItem.ProteinsPerPortion = null;
            mealItem.FatsPerPortion = null;
            mealItem.CarbohydratesPerPortion = null;
        }

        mealItem.Quantity = request.Quantity;
        mealItem.MealId = request.MealId;
        mealItem.ProductFoodId = request.ProductFoodId;
        mealItem.ReceptId = request.ReceptId;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(mealItem);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMealItem(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var mealItem = await _context.MealItems
            .VisibleTo(_context.Meals.VisibleTo(_context.MealPlans, User))
            .FirstOrDefaultAsync(i => i.Id == id);

        if (mealItem == null)
        {
            return NotFound("Продукт приёма пищи не найден");
        }

        var parentId = mealItem.MealId;
        await _context.LockMealAsync(parentId);
        await _context.Entry(mealItem).ReloadAsync();
        if (_context.Entry(mealItem).State == EntityState.Detached) return NotFound();
        if (mealItem.MealId != parentId || await MealStatusAsync(parentId) != "planned")
            return Conflict(MealAccess.MarkedMealMessage);
        _context.MealItems.Remove(mealItem);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    private Task<string?> MealStatusAsync(int mealId) =>
        _context.Meals.VisibleTo(_context.MealPlans, User).Where(meal => meal.Id == mealId)
            .Select(meal => (string?)meal.ConsumptionStatus).SingleOrDefaultAsync();
}
