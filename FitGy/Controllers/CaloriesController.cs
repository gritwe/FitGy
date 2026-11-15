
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

        if (goal != "maintenance" && goal != "loss" && goal != "gain")
            return BadRequest("Недопустимая цель питания");

        var profile = await _context.ProfileUsers
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
            return NotFound("Профиль пользователя не найден");

        if (profile.Height <= 0 || profile.Weight <= 0)
            return BadRequest("Укажите корректный рост и вес");

        var birthDate = profile.User.BirthDate;
        var today = DateOnly.FromDateTime(DateTime.Today);

        var age = today.Year - birthDate.Year;

        if (birthDate > today.AddYears(-age))
            age--;

        if (age < 18 || age > 120)
            return BadRequest("Расчёт доступен пользователям от 18 до 120 лет");

        double bmr = profile.User.Gender.Trim().ToLowerInvariant() switch
        {
            "мужской" => 10 * (double)profile.Weight
                + 6.25 * (double)profile.Height - 5 * age + 5,

            "женский" => 10 * (double)profile.Weight
                + 6.25 * (double)profile.Height - 5 * age - 161,

            _ => 0
        };

        if (bmr <= 0)
            return BadRequest("Для расчёта укажите мужской или женский пол");

        if (profile.TrainingFrequency < 0 || profile.TrainingFrequency > 7)
            return BadRequest("Количество тренировок должно быть от 0 до 7");

        var result = _calorieService.Calculate(profile, goal);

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
