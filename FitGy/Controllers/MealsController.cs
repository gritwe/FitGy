
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/meals")]
public class MealsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public MealsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetMeals()
    {
        var meals = await _context.Meals
            .VisibleTo(User)
            .AsNoTracking()
            .OrderBy(m => m.MealPlanId)
            .ThenBy(m => m.Time)
            .ToListAsync();

        return Ok(meals);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetMealById(int id)
    {
        var meal = await _context.Meals
            .VisibleTo(User)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);

        if (meal == null)
        {
            return NotFound("Приём пищи не найден");
        }

        return Ok(meal);
    }

    public record CreateMealRequest(
        string MealType,
        TimeOnly Time,
        int MealPlanId
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateMeal(
        [FromBody] CreateMealRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.MealType))
        {
            return BadRequest("Укажите тип приёма пищи");
        }

        var mealPlanExists = await _context.MealPlans.VisibleTo(User)
            .AnyAsync(p => p.Id == request.MealPlanId);

        if (!mealPlanExists)
        {
            return BadRequest("Указанный план питания не существует");
        }

        var meal = new Meal
        {
            MealType = request.MealType,
            Time = request.Time,
            MealPlanId = request.MealPlanId
        };

        _context.Meals.Add(meal);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetMealById),
            new { id = meal.Id },
            meal);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMeal(
        int id,
        [FromBody] CreateMealRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.MealType))
        {
            return BadRequest("Укажите тип приёма пищи");
        }

        var meal = await _context.Meals
            .VisibleTo(User)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (meal == null)
        {
            return NotFound("Приём пищи не найден");
        }

        var mealPlanExists = await _context.MealPlans.VisibleTo(User)
            .AnyAsync(p => p.Id == request.MealPlanId);

        if (!mealPlanExists)
        {
            return BadRequest("Указанный план питания не существует");
        }

        meal.MealType = request.MealType;
        meal.Time = request.Time;
        meal.MealPlanId = request.MealPlanId;

        await _context.SaveChangesAsync();

        return Ok(meal);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMeal(int id)
    {
        var meal = await _context.Meals
            .VisibleTo(User)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (meal == null)
        {
            return NotFound("Приём пищи не найден");
        }

        var hasMealItems = await _context.MealItems
            .AnyAsync(i => i.MealId == id);

        if (hasMealItems)
        {
            return Conflict("Нельзя удалить приём пищи, содержащий продукты");
        }

        _context.Meals.Remove(meal);

        await _context.SaveChangesAsync();

        return NoContent();
    }
}
