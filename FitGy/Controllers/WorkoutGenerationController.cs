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
    public sealed record GenerateRequest(DateOnly StartDate);

    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] DateOnly? startDate, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Valid(startDate)) return BadRequest("Укажите корректную дату начала (yyyy-MM-dd).");
        try { return Ok(await generation.PreviewAsync(userId, startDate!.Value, ct)); }
        catch (GenerationException ex) { return Conflict(ex.Message); }
    }

    [HttpPost]
    public async Task<IActionResult> Generate([FromBody] GenerateRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Valid(request.StartDate)) return BadRequest("Укажите корректную дату начала (yyyy-MM-dd).");
        try
        {
            var result = await generation.GenerateAsync(userId, request.StartDate, ct);
            return Created($"/api/workout-programs/{result.ProgramId}", result);
        }
        catch (GenerationException ex) { return Conflict(ex.Message); }
    }

    private static bool Valid(DateOnly? date) => date.HasValue && date.Value != default &&
        date.Value <= DateOnly.MaxValue.AddDays(-WorkoutSchedulingService.ProgramDays);
}
