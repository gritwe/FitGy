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

    /// <summary>
    /// Предварительное расписание на 28 дней из личной анкеты. Ничего не записывает в БД.
    /// Пример: GET /api/workout-calendar/preview?startDate=2026-11-23
    /// </summary>
    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] DateOnly? startDate, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!startDate.HasValue || !ValidStartDate(startDate.Value))
            return BadRequest("Укажите корректную дату начала в параметре startDate (yyyy-MM-dd).");

        var settings = await _context.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (settings is null)
            return Conflict("Сначала заполните анкету: PUT /api/training-settings.");

        try
        {
            return Ok(_calendar.Preview(startDate.Value, settings));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    /// <summary>
    /// Отображает 28 дней уже сохранённой программы. Будет использоваться генератором этапа 5.
    /// </summary>
    [HttpGet("program/{programId:int}")]
    public async Task<IActionResult> Program(int programId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var program = await _context.WorkoutPrograms.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == programId && x.UserId == userId, ct);
        if (program is null) return NotFound("Программа не найдена.");
        if (!ValidStartDate(program.StartDate) ||
            program.EndDate != program.StartDate.AddDays(WorkoutSchedulingService.ProgramDays - 1))
            return Conflict("Календарь этой программы не рассчитан на 28 дней.");

        var workouts = await _context.Workouts.AsNoTracking()
            .Where(x => x.WorkoutProgramId == programId)
            .OrderBy(x => x.Date)
            .ToListAsync(ct);
        try
        {
            return Ok(_calendar.FromSavedProgram(program.StartDate, workouts));
        }
        catch (ArgumentException ex)
        {
            return Conflict(ex.Message);
        }
    }

    private static bool ValidStartDate(DateOnly date) =>
        date != default && date <= DateOnly.MaxValue.AddDays(-WorkoutSchedulingService.ProgramDays);
}
