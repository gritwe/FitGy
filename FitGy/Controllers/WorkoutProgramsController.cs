
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-programs")]
public class WorkoutProgramsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly UserManager<User> _userManager;

    public WorkoutProgramsController(
        FitGyDbContext context,
        UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private string? CurrentUserId =>
        _userManager.GetUserId(User);

    public record WorkoutProgramResponse(
        int Id,
        string Name,
        string Goal,
        DateOnly StartDate,
        DateOnly EndDate,
        int WorkoutsPerWeek,
        string Status
    );

    public record CreateWorkoutProgramRequest(
        string Name,
        string Goal,
        DateOnly StartDate,
        DateOnly EndDate,
        int WorkoutsPerWeek,
        string Status
    );

    private static WorkoutProgramResponse ToResponse(
        WorkoutProgram program)
    {
        return new WorkoutProgramResponse(
            program.Id,
            program.Name,
            program.Goal,
            program.StartDate,
            program.EndDate,
            program.WorkoutsPerWeek,
            program.Status
        );
    }

    private static string? ValidateRequest(
        CreateWorkoutProgramRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Goal) ||
            string.IsNullOrWhiteSpace(request.Status))
        {
            return "Название, цель и статус обязательны";
        }

        if (request.StartDate == default ||
            request.EndDate == default ||
            request.EndDate < request.StartDate)
        {
            return "Укажите корректный период программы";
        }

        if (request.WorkoutsPerWeek < 1 ||
            request.WorkoutsPerWeek > 7)
        {
            return "Количество тренировок в неделю должно быть от 1 до 7";
        }

        return null;
    }

    [HttpGet]
    public async Task<IActionResult> GetWorkoutPrograms()
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var programs = await _context.WorkoutPrograms
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.StartDate)
            .Select(p => new WorkoutProgramResponse(
                p.Id,
                p.Name,
                p.Goal,
                p.StartDate,
                p.EndDate,
                p.WorkoutsPerWeek,
                p.Status))
            .ToListAsync();

        return Ok(programs);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutProgramById(int id)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var program = await _context.WorkoutPrograms
            .AsNoTracking()
            .Where(p => p.Id == id && p.UserId == userId)
            .Select(p => new WorkoutProgramResponse(
                p.Id,
                p.Name,
                p.Goal,
                p.StartDate,
                p.EndDate,
                p.WorkoutsPerWeek,
                p.Status))
            .FirstOrDefaultAsync();

        if (program == null)
            return NotFound("Тренировочная программа не найдена");

        return Ok(program);
    }

    [HttpPost]
    public async Task<IActionResult> CreateWorkoutProgram(
        [FromBody] CreateWorkoutProgramRequest request)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var validationError = ValidateRequest(request);

        if (validationError != null)
            return BadRequest(validationError);

        var program = new WorkoutProgram
        {
            UserId = userId,
            Name = request.Name,
            Goal = request.Goal,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            WorkoutsPerWeek = request.WorkoutsPerWeek,
            Status = request.Status
        };

        _context.WorkoutPrograms.Add(program);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetWorkoutProgramById),
            new { id = program.Id },
            ToResponse(program));
    }


    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateWorkoutProgram(
        int id,
        [FromBody] CreateWorkoutProgramRequest request)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var validationError = ValidateRequest(request);

        if (validationError != null)
            return BadRequest(validationError);

        var program = await _context.WorkoutPrograms
            .FirstOrDefaultAsync(p =>
                p.Id == id && p.UserId == userId);

        if (program == null)
            return NotFound("Тренировочная программа не найдена.");

        var hasWorkouts = await _context.Workouts
            .AnyAsync(w => w.WorkoutProgramId == id);

        if (hasWorkouts)
        {
            // Не допускаем изменения структуры существующей программы.
            if (program.StartDate != request.StartDate ||
                program.EndDate != request.EndDate ||
                program.WorkoutsPerWeek != request.WorkoutsPerWeek)
            {
                return Conflict(
                    "Нельзя менять период и частоту программы, " +
                    "в которой уже созданы тренировки.");
            }
        }

        program.Name = request.Name;
        program.Goal = request.Goal;
        program.StartDate = request.StartDate;
        program.EndDate = request.EndDate;
        program.WorkoutsPerWeek = request.WorkoutsPerWeek;
        program.Status = request.Status;

        await _context.SaveChangesAsync();

        return Ok(ToResponse(program));
    }


    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteWorkoutProgram(int id)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var program = await _context.WorkoutPrograms
            .FirstOrDefaultAsync(p =>
                p.Id == id && p.UserId == userId);

        if (program == null)
            return NotFound("Тренировочная программа не найдена");

        var hasWorkouts = await _context.Workouts
            .AnyAsync(w => w.WorkoutProgramId == id);

        if (hasWorkouts)
        {
            return Conflict(
                "Нельзя удалить программу, содержащую тренировки");
        }

        _context.WorkoutPrograms.Remove(program);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
