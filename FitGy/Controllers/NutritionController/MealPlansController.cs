using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
