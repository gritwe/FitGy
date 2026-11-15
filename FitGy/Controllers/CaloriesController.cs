
using FitGy.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FitGy.Controllers;

[ApiController]
[Route("api/calories")]
[Authorize]
public class CaloriesController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public CaloriesController(FitGyDbContext context)
    {
        _context = context;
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

        double activityFactor = profile.TrainingFrequency switch
        {
            0 => 1.2,
            <= 2 => 1.375,
            <= 4 => 1.55,
            <= 6 => 1.725,
            _ => 1.9
        };

        double maintenanceCalories = Math.Round(bmr * activityFactor);

        double goalFactor = goal switch
        {
            "loss" => 0.85,
            "gain" => 1.10,
            _ => 1.0
        };

        double dailyCalories = Math.Round(maintenanceCalories * goalFactor);

        double proteins = Math.Round(dailyCalories * 0.25 / 4);
        double fats = Math.Round(dailyCalories * 0.30 / 9);
        double carbohydrates = Math.Round(dailyCalories * 0.45 / 4);

        return Ok(new
        {
            goal,
            age,
            basalMetabolicRate = Math.Round(bmr),
            activityFactor,
            maintenanceCalories,
            dailyCalories,
            proteins,
            fats,
            carbohydrates
        });
    }

}
