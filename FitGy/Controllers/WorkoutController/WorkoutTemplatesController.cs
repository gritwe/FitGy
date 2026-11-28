using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-templates")]
public sealed class WorkoutTemplatesController(WorkoutTemplateService templates) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        UserId is null ? Unauthorized() : Ok(await templates.ListAsync(UserId, ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        var template = await templates.GetAsync(UserId, id, ct);
        return template is null ? NotFound() : Ok(template);
    }

    [HttpPost("from-workout")]
    public async Task<IActionResult> Create([FromBody] WorkoutTemplateService.CreateRequest request, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        try
        {
            var template = await templates.CreateAsync(UserId, request, ct);
            return Created($"/api/workout-templates/{template.Id}", template);
        }
        catch (WorkoutTemplateService.TemplateException e)
        { return StatusCode(e.Status, new { error = e.Message }); }
    }

    [HttpPost("{id:int}/apply/{workoutId:int}")]
    public async Task<IActionResult> Apply(int id, int workoutId, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        try { return Ok(await templates.ApplyAsync(UserId, id, workoutId, ct)); }
        catch (WorkoutTemplateService.TemplateException e)
        { return StatusCode(e.Status, new { error = e.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> CreateCustom([FromBody] WorkoutTemplateService.CustomRequest request, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        try
        {
            var template = await templates.CreateCustomAsync(UserId, request, ct);
            return CreatedAtAction(nameof(Get), new { id = template.Id }, template);
        }
        catch (WorkoutTemplateService.TemplateException e)
        { return StatusCode(e.Status, new { error = e.Message }); }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        try { await templates.DeleteAsync(UserId, id, ct); return NoContent(); }
        catch (WorkoutTemplateService.TemplateException e)
        { return StatusCode(e.Status, new { error = e.Message }); }
    }

    [HttpPost("{id:int}/schedule")]
    public async Task<IActionResult> Schedule(int id, WorkoutTemplateService.ScheduleRequest request, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        try
        {
            var workout = await templates.ScheduleAsync(UserId, id, request, ct);
            return Created($"/api/workout-editing/workouts/{workout.WorkoutId}", workout);
        }
        catch (WorkoutTemplateService.TemplateException e)
        { return StatusCode(e.Status, new { error = e.Message }); }
    }
}
