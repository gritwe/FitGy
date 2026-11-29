using FitGy.DTOs;
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/workout-results")]
[Authorize]
public class WorkoutResultsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly UserManager<User> _userManager;

    public WorkoutResultsController(
        FitGyDbContext context,
        UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private string? CurrentUserId =>
        _userManager.GetUserId(User);

    private IQueryable<WorkoutResult> UserWorkoutResults(
        string userId)
    {
        return _context.WorkoutResults.Where(r =>
            _context.Workouts.Any(w =>
                w.Id == r.WorkoutId &&
                _context.WorkoutPrograms.Any(p =>
                    p.Id == w.WorkoutProgramId &&
                    p.UserId == userId)));
    }

    private static IQueryable<WorkoutResultResponse> Project(IQueryable<WorkoutResult> query) =>
        query
            .Select(r => new WorkoutResultResponse(
                r.Id,
                r.Sets,
                r.Repetitions,
                r.Weight,
                r.DurationSeconds,
                r.WorkoutId,
                r.ExerciseId,
                r.WorkoutSessionId));

    [HttpGet]
    public async Task<IActionResult> GetWorkoutResults()
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var query = UserWorkoutResults(userId)
            .AsNoTracking()
            .OrderBy(r => r.WorkoutId)
            .ThenBy(r => r.Id);

        var results = await Project(query).ToListAsync();

        return Ok(results);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutResultById(
        int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var query = UserWorkoutResults(userId)
            .AsNoTracking()
            .Where(r => r.Id == id);

        var result = await Project(query).FirstOrDefaultAsync();

        if (result == null)
        {
            return NotFound(
                "Результат тренировки не найден.");
        }

        return Ok(result);
    }
}
