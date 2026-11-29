using FitGy.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using FitGy.Services;

namespace FitGy.Controllers;

[ApiController]
[Route("api/calories")]
[Authorize]
public class CaloriesController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly CalorieCalculationService _calorieService;

    public CaloriesController(
        FitGyDbContext context,
        CalorieCalculationService calorieService)
    {
        _context = context;
        _calorieService = calorieService;
    }

    [HttpGet("calculate")]
    public async Task<IActionResult> Calculate([FromQuery] string goal = "maintenance")
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId == null)
            return Unauthorized();

        goal = goal.Trim().ToLowerInvariant();

        var profile = await (from entry in _context.ProfileUsers.AsNoTracking()
                             join account in _context.Users on entry.UserId equals account.Id
                             where entry.UserId == userId
                             select new { Entry = entry, Account = account }).FirstOrDefaultAsync();

        if (profile == null)
            return NotFound("Профиль пользователя не найден");

        var days = await _context.TrainingSettings.Where(settings => settings.UserId == userId)
            .Select(settings => (int?)settings.DaysPerWeek).SingleOrDefaultAsync();
        var (result, error) = _calorieService.TryCalculate(profile.Entry, profile.Account, goal, trainingDays: days);
        if (result == null)
            return BadRequest(error);

        return Ok(new
        {
            goal,
            age = result.Age,
            basalMetabolicRate = result.Bmr,
            activityFactor = result.ActivityFactor,
            maintenanceCalories = result.MaintenanceCalories,
            dailyCalories = result.DailyCalories,
            proteins = result.Proteins,
            fats = result.Fats,
            carbohydrates = result.Carbohydrates
        });
    }

}
