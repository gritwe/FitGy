using System.Security.Claims;
using FitGy.Data;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-calendar")]
public sealed class WorkoutCalendarController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly WorkoutCalendarService _calendar;

    public WorkoutCalendarController(FitGyDbContext context, WorkoutCalendarService calendar)
    {
        _context = context;
        _calendar = calendar;
    }

    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] DateOnly? startDate, CancellationToken ct,
        [FromQuery] int weeks = WorkoutSchedulingService.DefaultProgramWeeks)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (weeks is < 1 or > WorkoutSchedulingService.MaxProgramWeeks)
            return BadRequest("Укажите продолжительность программы от 1 до 8 недель.");
        if (!startDate.HasValue || !WorkoutSchedulingService.IsValidStartDate(startDate.Value, weeks))
            return BadRequest("Укажите корректную дату начала в формате yyyy-MM-dd.");

        var settings = await _context.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (settings is null)
            return Conflict("Сначала заполните анкету: PUT /api/training-settings.");

        try
        {
            return Ok(_calendar.Preview(startDate.Value, settings, weeks));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("program/{programId:int}")]
    public async Task<IActionResult> Program(int programId, CancellationToken ct, [FromQuery] DateOnly? asOf = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var program = await _context.WorkoutPrograms.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == programId && x.UserId == userId, ct);
        if (program is null) return NotFound("Программа не найдена.");
        if (!WorkoutSchedulingService.IsSupportedProgramPeriod(program.StartDate, program.EndDate))
            return Conflict("Календарь поддерживает программы продолжительностью от 1 до 8 полных недель.");

        var workouts = await _context.Workouts.AsNoTracking()
            .Where(x => x.WorkoutProgramId == programId)
            .OrderBy(x => x.Date)
            .ToListAsync(ct);
        var sessions = await _context.WorkoutSessions.AsNoTracking()
            .Where(s => _context.Workouts.Any(workout => workout.Id == s.WorkoutId && workout.WorkoutProgramId == programId))
            .ToDictionaryAsync(s => s.WorkoutId, s => s.Status, ct);
        var withResults = await _context.WorkoutResults.AsNoTracking()
            .Where(r => _context.Workouts.Any(workout => workout.Id == r.WorkoutId && workout.WorkoutProgramId == programId))
            .Select(r => r.WorkoutId).Distinct().ToListAsync(ct);
        var completed = withResults.ToHashSet();
        var today = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var workout in workouts)
        {
            if (sessions.TryGetValue(workout.Id, out var status))
                workout.Status = status;
            else if (completed.Contains(workout.Id))
                workout.Status = "Completed";
            else if (workout.Date < today && workout.Status == "Planned")
                workout.Status = "Skipped";
        }
        try
        {
            return Ok(_calendar.FromSavedProgram(program.StartDate, program.EndDate, workouts));
        }
        catch (ArgumentException ex)
        {
            return Conflict(ex.Message);
        }
    }
}
