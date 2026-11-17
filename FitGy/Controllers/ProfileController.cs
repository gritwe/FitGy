
using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;


namespace FitGy.Controllers;

[ApiController]
[Route("api/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly FitGyDbContext _context;

    private readonly UserManager<User> _users;

    public ProfileController(FitGyDbContext context, UserManager<User> users)
    {
        _context = context;
        _users = users;
    }


    public record CreateProfileRequest(
        decimal Height,
        decimal Weight,
        string FitnessLevel,
        int TrainingFrequency,
        string AvailableEquipment,
        string Restrictions,
        string Preferences,
        string? TrainingGoal = null
    );


    [HttpGet("me")]
    public async Task<IActionResult> GetMyProfile()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId == null)
        {
            return Unauthorized();
        }

        var account = await _users.GetUserAsync(User);
        if (account == null)
            return Unauthorized();

        var profile = await _context.ProfileUsers.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == userId);
        var nutrition = await _context.NutritionSettings.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new
            {
                s.Goal, s.ActivityLevel, s.Preferences, s.ExcludedProductIds, s.Allergens, s.Restrictions,
                s.DailyCalories, s.Proteins, s.Fats, s.Carbohydrates, s.CalculatedAtUtc
            })
            .SingleOrDefaultAsync();

        return Ok(new
        {
            id = profile?.Id,
            userId,
            account.FullName,
            account.UserName,
            account.Email,
            account.EmailConfirmed,
            account.BirthDate,
            age = CalorieCalculationService.AgeOn(account.BirthDate, DateOnly.FromDateTime(DateTime.Today)),
            account.Gender,
            height = profile?.Height,
            weight = profile?.Weight,
            fitnessLevel = profile?.FitnessLevel,
            trainingFrequency = profile?.TrainingFrequency,
            availableEquipment = profile?.AvailableEquipment,
            restrictions = profile?.Restrictions,
            preferences = profile?.Preferences,
            trainingGoal = profile?.TrainingGoal,
            nutrition
        });
    }


    [HttpPost]
    public async Task<IActionResult> CreateProfile(
        [FromBody] CreateProfileRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId == null)
        {
            return Unauthorized();
        }


        if (!IsTrainingGoalValid(request.TrainingGoal) ||
            request.Height <= 0 ||
            request.Weight <= 0 ||
            request.TrainingFrequency < 0 ||
            request.TrainingFrequency > 7)
        {
            return BadRequest("Некорректные параметры профиля.");
        }


        var existingProfile = await _context.ProfileUsers
            .AnyAsync(p => p.UserId == userId);

        if (existingProfile)
        {
            return Conflict("Профиль пользователя уже существует.");
        }

        var profile = new ProfileUser
        {
            UserId = userId,
            Height = request.Height,
            Weight = request.Weight,
            FitnessLevel = request.FitnessLevel,
            TrainingFrequency = request.TrainingFrequency,
            TrainingGoal = request.TrainingGoal,
            AvailableEquipment = request.AvailableEquipment,
            Restrictions = request.Restrictions,
            Preferences = request.Preferences
        };

        _context.ProfileUsers.Add(profile);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetMyProfile),
            new { },
            new { message = "Профиль успешно создан" });
    }


    [HttpPut]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateProfileRequest request)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId == null)
        {
            return Unauthorized();
        }

        if (!IsTrainingGoalValid(request.TrainingGoal) ||
            request.Height <= 0 ||
            request.Weight <= 0 ||
            request.TrainingFrequency < 0 ||
            request.TrainingFrequency > 7)
        {
            return BadRequest("Некорректные параметры профиля.");
        }

        var profile = await _context.ProfileUsers
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Профиль пользователя не найден.");
        }

        profile.Height = request.Height;
        profile.Weight = request.Weight;
        profile.FitnessLevel = request.FitnessLevel;
        profile.TrainingFrequency = request.TrainingFrequency;
        profile.TrainingGoal = request.TrainingGoal ?? profile.TrainingGoal;
        profile.AvailableEquipment = request.AvailableEquipment;
        profile.Restrictions = request.Restrictions;
        profile.Preferences = request.Preferences;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Профиль успешно обновлён"
        });
    }



    public record UpdateProfileRequest(
        decimal Height,
        decimal Weight,
        string FitnessLevel,
        int TrainingFrequency,
        string AvailableEquipment,
        string Restrictions,
        string Preferences,
        string? TrainingGoal = null
    );



    public record PersonalDetailsRequest(
        [Required, StringLength(120)] string FullName,
        [Required, StringLength(100)] string Login,
        DateOnly BirthDate,
        [Required, StringLength(20)] string Gender);

    [HttpPut("personal")]
    public async Task<IActionResult> UpdatePersonalDetails(
        PersonalDetailsRequest request, [FromServices] SignInManager<User> signIn)
    {
        var account = await _users.GetUserAsync(User);
        if (account == null)
            return Unauthorized();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var age = CalorieCalculationService.AgeOn(request.BirthDate, today);
        var gender = request.Gender.Trim().ToLowerInvariant();
        if (age is < 0 or > 120 || request.BirthDate > today || gender is not ("мужской" or "женский"))
            return BadRequest("Укажите корректные дату рождения и пол.");

        account.FullName = request.FullName.Trim();
        account.UserName = request.Login.Trim();
        account.BirthDate = request.BirthDate;
        account.Gender = gender;
        var result = await _users.UpdateAsync(account);
        if (!result.Succeeded)
            return BadRequest(result.Errors.Select(error => error.Description));

        await signIn.RefreshSignInAsync(account);
        return NoContent();
    }

    private static bool IsTrainingGoalValid(string? goal) =>
        goal is null or "loss" or "gain" or "maintenance" or "fitness" or "strength" or "endurance";
}