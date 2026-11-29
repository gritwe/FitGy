using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Models.Nutrition;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/meal-plans")]
public class MealPlansController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public MealPlansController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetMealPlans()
    {
        var mealPlans = await _context.MealPlans
            .VisibleTo(User)
            .AsNoTracking()
            .OrderBy(p => p.StartDate)
            .ThenBy(p => p.Id)
            .ToListAsync();

        return Ok(mealPlans);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetMealPlanById(int id)
    {
        var mealPlan = await _context.MealPlans
            .VisibleTo(User)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        if (mealPlan == null)
        {
            return NotFound("План питания не найден");
        }

        return Ok(mealPlan);
    }

    public record CreateMealPlanRequest(
        string Goal,
        int DailyCalories,
        decimal Proteins,
        decimal Fats,
        decimal Carbohydrates,
        DateOnly StartDate,
        DateOnly EndDate,
        string Status
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateMealPlan(
        [FromBody] CreateMealPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Goal))
        {
            return BadRequest("Укажите цель плана питания.");
        }

        if (request.DailyCalories <= 0)
        {
            return BadRequest("Суточная калорийность должна быть больше нуля.");
        }

        if (request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Количество БЖУ не может быть отрицательным.");
        }

        if (request.StartDate == default ||
            request.EndDate == default)
        {
            return BadRequest("Укажите даты начала и окончания плана.");
        }

        if (request.EndDate < request.StartDate)
        {
            return BadRequest("Дата окончания не может быть раньше даты начала.");
        }

        if (string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Укажите статус плана питания.");
        }

        var mealPlan = new MealPlan
        {
            Goal = request.Goal,
            DailyCalories = request.DailyCalories,
            Proteins = request.Proteins,
            Fats = request.Fats,
            Carbohydrates = request.Carbohydrates,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = request.Status
        };

        _context.MealPlans.Add(mealPlan);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetMealPlanById),
            new { id = mealPlan.Id },
            mealPlan);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMealPlan(
        int id,
        [FromBody] CreateMealPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Goal))
        {
            return BadRequest("Укажите цель плана питания");
        }

        if (request.DailyCalories <= 0)
        {
            return BadRequest("Суточная калорийность должна быть больше нуля");
        }

        if (request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Количество БЖУ не может быть отрицательным");
        }

        if (request.StartDate == default ||
            request.EndDate == default)
        {
            return BadRequest("Укажите даты начала и окончания плана");
        }

        if (request.EndDate < request.StartDate)
        {
            return BadRequest("Дата окончания не может быть раньше даты начала");
        }

        if (string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Укажите статус плана питания");
        }

        var mealPlan = await _context.MealPlans
            .VisibleTo(User)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (mealPlan == null)
        {
            return NotFound("План питания не найден");
        }

        if (mealPlan.UserId != null &&
            (mealPlan.StartDate != request.StartDate ||
             mealPlan.EndDate != request.EndDate))
                {
                    return Conflict("Даты пользовательского плана изменяются при генерации нового плана.");
                }

        if (await _context.Meals.AnyAsync(meal => meal.MealPlanId == id &&
            (meal.ConsumptionStatus != "planned" || meal.Date < request.StartDate || meal.Date > request.EndDate)))
            return Conflict("Изменение затрагивает отмеченные приёмы пищи или исключает часть дней.");
        mealPlan.Goal = request.Goal;
        mealPlan.DailyCalories = request.DailyCalories;
        mealPlan.Proteins = request.Proteins;
        mealPlan.Fats = request.Fats;
        mealPlan.Carbohydrates = request.Carbohydrates;
        mealPlan.StartDate = request.StartDate;
        mealPlan.EndDate = request.EndDate;
        mealPlan.Status = request.Status;

        await _context.SaveChangesAsync();

        return Ok(mealPlan);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMealPlan(int id)
    {
        var mealPlan = await _context.MealPlans
            .VisibleTo(User)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (mealPlan == null)
        {
            return NotFound("План питания не найден");
        }

        var hasMeals = await _context.Meals
            .AnyAsync(m => m.MealPlanId == id);

        if (hasMeals)
        {
            return Conflict("Нельзя удалить план питания, содержащий приёмы пищи");
        }

        _context.MealPlans.Remove(mealPlan);
        await _context.SaveChangesAsync();

        return NoContent();
    }

}
