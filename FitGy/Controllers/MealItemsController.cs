
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
            .VisibleTo(User)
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
            .VisibleTo(User)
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

        var mealExists = await _context.Meals.VisibleTo(User)
            .AnyAsync(m => m.Id == request.MealId);

        if (!mealExists)
        {
            return BadRequest("Указанный приём пищи не существует");
        }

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

        var mealItem = await _context.MealItems
            .VisibleTo(User)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (mealItem == null)
        {
            return NotFound("Продукт приёма пищи не найден");
        }

        var mealExists = await _context.Meals.VisibleTo(User)
            .AnyAsync(m => m.Id == request.MealId);

        if (!mealExists)
        {
            return BadRequest("Указанный приём пищи не существует");
        }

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

        if (mealItem.ReceptId != request.ReceptId)
        {
            mealItem.PlannedRecipeName = null;
            mealItem.PlannedCookingMethod = null;
            mealItem.PlannedIngredientsJson = null;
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

        return Ok(mealItem);
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMealItem(int id)
    {
        var mealItem = await _context.MealItems
            .VisibleTo(User)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (mealItem == null)
        {
            return NotFound("Продукт приёма пищи не найден");
        }

        _context.MealItems.Remove(mealItem);

        await _context.SaveChangesAsync();

        return NoContent();
    }



}
