using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using FitGy.Models.Nutrition;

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
            .VisibleTo(_context.MealPlans, User)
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
            .VisibleTo(_context.MealPlans, User)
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
        int MealPlanId,
        DateOnly? Date = null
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

        var plan = await _context.MealPlans.VisibleTo(User).SingleOrDefaultAsync(p => p.Id == request.MealPlanId);
        if (plan == null)
        {
            return BadRequest("Указанный план питания не существует");
        }
        var date = request.Date ?? plan.StartDate;
        if (date < plan.StartDate || date > plan.EndDate) return BadRequest("Дата должна входить в период плана.");

        var meal = new Meal
        {
            MealType = request.MealType,
            Time = request.Time,
            Date = date,
            MealPlanId = request.MealPlanId
        };

        _context.Meals.Add(meal);

        if (!await SaveMealAsync()) return Conflict("Этот приём пищи уже существует.");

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

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.LockMealAsync(id);
        var meal = await _context.Meals
            .VisibleTo(_context.MealPlans, User)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (meal == null)
        {
            return NotFound("Приём пищи не найден");
        }

        if (meal.ConsumptionStatus != "planned") return Conflict(MealAccess.MarkedMealMessage);
        var plan = await _context.MealPlans.VisibleTo(User).SingleOrDefaultAsync(p => p.Id == request.MealPlanId);
        if (plan == null)
        {
            return BadRequest("Указанный план питания не существует");
        }
        var date = request.Date ?? meal.Date;
        if (date < plan.StartDate || date > plan.EndDate) return BadRequest("Дата должна входить в период плана.");

        meal.MealType = request.MealType;
        meal.Time = request.Time;
        meal.Date = date;
        meal.MealPlanId = request.MealPlanId;

        if (!await SaveMealAsync()) return Conflict("Этот приём пищи уже существует.");
        await transaction.CommitAsync();

        return Ok(meal);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMeal(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.LockMealAsync(id);
        var meal = await _context.Meals
            .VisibleTo(_context.MealPlans, User)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (meal == null)
        {
            return NotFound("Приём пищи не найден");
        }
        if (meal.ConsumptionStatus != "planned") return Conflict(MealAccess.MarkedMealMessage);

        var hasMealItems = await _context.MealItems
            .AnyAsync(i => i.MealId == id);

        if (hasMealItems)
        {
            return Conflict("Нельзя удалить приём пищи, содержащий продукты");
        }

        _context.Meals.Remove(meal);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }
    private async Task<bool> SaveMealAsync()
    {
        try { await _context.SaveChangesAsync(); return true; }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Meals_MealPlanId_Date_MealType_Time" })
        {
            return false;
        }
    }
}
