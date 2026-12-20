using FitGy.Data;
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
}
