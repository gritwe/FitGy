using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Today([FromQuery] DateOnly? date, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var selected = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (selected < new DateOnly(2000, 1, 1) || selected > new DateOnly(2100, 12, 31))
            return BadRequest("Некорректная дата.");
        return Ok(await dashboard.GetAsync(userId, selected, ct));
    }
}
