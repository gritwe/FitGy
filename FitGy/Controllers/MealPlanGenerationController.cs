using FitGy.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FitGy.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using FitGy.Services;

namespace FitGy.Controllers
{
    [ApiController]
    [Route("api/meal-plans")]
    [Authorize]
    public class MealPlanGenerationController : ControllerBase
    {
        private readonly FitGyDbContext _context;

        public MealPlanGenerationController(
            FitGyDbContext context,
            CalorieCalculationService calorieService)
        {
            _context = context;
            _calorieService = calorieService;
        }

        private readonly CalorieCalculationService _calorieService;

        [HttpPost("generate")]
        public async Task<IActionResult> Generate(
            [FromBody] MealPlanGenerationRequest request)
        {
            if (request.Goal != "maintenance" &&
                request.Goal != "loss" &&
                request.Goal != "gain")
            {
                return BadRequest(new
                {
                    message = "Недопустимая цель питания"
                });
            }

            if (request.DurationDays != 7 &&
                request.DurationDays != 14 &&
                request.DurationDays != 30)
            {
                return BadRequest(new
                {
                    message = "Продолжительность должна составлять 7, 14 или 30 дней"
                });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var profile = await _context.ProfileUsers
                .AsNoTracking()
                .Include(p => p.User)
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (profile == null)
            {
                return BadRequest(new
                {
                    message = "Заполните профиль перед генерацией плана питания"
                });
            }

            var goal = request.Goal.Trim().ToLowerInvariant();
            var (calories, error) = _calorieService.TryCalculate(profile, goal);
            if (calories == null)
                return BadRequest(new { message = error });

            return Ok(new
            {
                message = "Параметры генерации успешно проверены",
                goal,
                request.MealsPerDay,
                request.DurationDays,
                request.StartDate,
                request.DietaryRestrictions,
                request.FoodPreferences,

                dailyCalories = calories.DailyCalories,
                proteins = calories.Proteins,
                fats = calories.Fats,
                carbohydrates = calories.Carbohydrates
            });
        }
    }
}