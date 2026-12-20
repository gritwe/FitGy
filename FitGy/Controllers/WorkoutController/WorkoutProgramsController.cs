using FitGy.DTOs;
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

    private static IQueryable<WorkoutProgramResponse> Project(IQueryable<WorkoutProgram> query) =>
        query
            .Select(p => new WorkoutProgramResponse(
                p.Id,
                p.Name,
                p.Goal,
                p.StartDate,
                p.EndDate,
                p.WorkoutsPerWeek,
                p.Status,
                p.IsArchived));

    [HttpGet]
    public async Task<IActionResult> GetWorkoutPrograms()
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var query = _context.WorkoutPrograms
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.StartDate);

        var programs = await Project(query).ToListAsync();

        return Ok(programs);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutProgramById(int id)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var query = _context.WorkoutPrograms
            .AsNoTracking()
            .Where(p => p.Id == id && p.UserId == userId);

        var program = await Project(query).FirstOrDefaultAsync();

        if (program == null)
            return NotFound("Тренировочная программа не найдена");

        return Ok(program);
    }
}
