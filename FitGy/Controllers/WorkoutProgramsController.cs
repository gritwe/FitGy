
using FitGy.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;


namespace FitGy.Controllers;

[ApiController]
[Route("api/workout-programs")]
public class WorkoutProgramsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public WorkoutProgramsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetWorkoutPrograms()
    {
        var programs = await _context.WorkoutPrograms
            .AsNoTracking()
            .ToListAsync();

        return Ok(programs);
    }



    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutProgramById(int id)
    {
        var program = await _context.WorkoutPrograms
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        if (program == null)
        {
            return NotFound("Тренировочная программа не найдена");
        }

        return Ok(program);
    }



    public record CreateWorkoutProgramRequest(
        string Name,
        string Goal,
        DateOnly StartDate,
        DateOnly EndDate,
        int WorkoutsPerWeek,
        string Status
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateWorkoutProgram(
        [FromBody] CreateWorkoutProgramRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Goal) ||
            string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Название, цель и статус обязательны");
        }

        if (request.StartDate == default ||
            request.EndDate == default ||
            request.EndDate < request.StartDate)
        {
            return BadRequest("Укажите корректный период программы");
        }

        if (request.WorkoutsPerWeek < 1 ||
            request.WorkoutsPerWeek > 7)
        {
            return BadRequest(
                "Количество тренировок в неделю должно быть от 1 до 7");
        }

        var program = new WorkoutProgram
        {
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
            program);
    }



    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateWorkoutProgram(
        int id,
        [FromBody] CreateWorkoutProgramRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Goal) ||
            string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Название, цель и статус обязательны");
        }

        if (request.StartDate == default ||
            request.EndDate == default ||
            request.EndDate < request.StartDate)
        {
            return BadRequest("Укажите корректный период программы");
        }

        if (request.WorkoutsPerWeek < 1 ||
            request.WorkoutsPerWeek > 7)
        {
            return BadRequest(
                "Количество тренировок в неделю должно быть от 1 до 7");
        }

        var program = await _context.WorkoutPrograms
            .FirstOrDefaultAsync(p => p.Id == id);

        if (program == null)
        {
            return NotFound("Тренировочная программа не найдена");
        }

        program.Name = request.Name;
        program.Goal = request.Goal;
        program.StartDate = request.StartDate;
        program.EndDate = request.EndDate;
        program.WorkoutsPerWeek = request.WorkoutsPerWeek;
        program.Status = request.Status;

        await _context.SaveChangesAsync();

        return Ok(program);
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteWorkoutProgram(int id)
    {
        var program = await _context.WorkoutPrograms
            .FirstOrDefaultAsync(p => p.Id == id);

        if (program == null)
        {
            return NotFound("Тренировочная программа не найдена.");
        }

        _context.WorkoutPrograms.Remove(program);

        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutById(int id)
    {
        var workout = await _context.Workouts
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == id);

        if (workout == null)
        {
            return NotFound("Тренировка не найдена.");
        }

        return Ok(workout);
    }






}
