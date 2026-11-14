
using FitGy.Data;
using FitGy.Models;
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

    public ProfileController(FitGyDbContext context)
    {
        _context = context;
    }


    public record CreateProfileRequest(
        decimal Height,
        decimal Weight,
        string FitnessLevel,
        int TrainingFrequency,
        string AvailableEquipment,
        string Restrictions,
        string Preferences
    );


    [HttpGet("me")]
    public async Task<IActionResult> GetMyProfile()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (userId == null)
        {
            return Unauthorized();
        }

        var profile = await _context.ProfileUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Профиль пользователя ещё не создан.");
        }

        return Ok(profile);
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


        if (request.Height <= 0 ||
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

        if (request.Height <= 0 ||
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
        string Preferences
    );



}
