using FitGy.DTOs;
using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-generation")]
public sealed class WorkoutGenerationController(WorkoutGenerationService generation) : ControllerBase
{
    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] DateOnly? startDate, CancellationToken ct,
        [FromQuery] int weeks = WorkoutSchedulingService.DefaultProgramWeeks)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Valid(startDate, weeks))
            return BadRequest("Укажите корректную дату начала и период от 1 до 8 недель.");
        try { return Ok(await generation.PreviewAsync(userId, startDate!.Value, ct, weeks)); }
        catch (GenerationException ex) { return Conflict(ex.Message); }
    }

    [HttpPost]
    public async Task<IActionResult> Generate([FromBody] GenerateRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Valid(request.StartDate, request.Weeks))
            return BadRequest("Укажите корректную дату начала и период от 1 до 8 недель.");
        if (request.PreviewToken is { Length: not 64 })
            return BadRequest("Обновите предварительный просмотр перед сохранением.");
        try
        {
            var result = await generation.GenerateAsync(userId, request.StartDate, ct,
                request.Weeks, request.PreviewToken);
            return Created($"/api/workout-programs/{result.ProgramId}", result);
        }
        catch (GenerationException ex) { return Conflict(ex.Message); }
    }

    private static bool Valid(DateOnly? date, int weeks) =>
        date.HasValue && WorkoutSchedulingService.IsValidStartDate(date.Value, weeks);
}
