using System.ComponentModel.DataAnnotations;
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
public sealed class AdminController(UserManager<User> users, FitGyDbContext db, IWebHostEnvironment environment)
    : ControllerBase
{
    [HttpGet("/html/admin.html")]
    public IActionResult Page()
    {
        Response.Headers.CacheControl = "no-store";
        return PhysicalFile(Path.Combine(environment.ContentRootPath, "Pages", "admin.html"), "text/html; charset=utf-8");
    }

    [HttpGet("/api/admin/users")]
    public async Task<IActionResult> ListUsers([FromQuery, StringLength(256)] string? search,
        [FromQuery, Range(0, 1000000)] int skip = 0, CancellationToken cancellationToken = default)
    {
        var query = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(u => (u.NormalizedUserName != null && u.NormalizedUserName.Contains(term)) ||
                                     (u.NormalizedEmail != null && u.NormalizedEmail.Contains(term)));
        }
        const int pageSize = 50;
        var now = DateTimeOffset.UtcNow;
        var items = await query.OrderBy(u => u.NormalizedUserName).ThenBy(u => u.Id).Skip(skip).Take(pageSize)
            .Select(u => new
            {
                u.Id, Login = u.UserName, u.Email, u.EmailConfirmed,
                Locked = u.LockoutEnabled && u.LockoutEnd > now,
                Roles = (from membership in db.UserRoles
                         join role in db.Roles on membership.RoleId equals role.Id
                         where membership.UserId == u.Id orderby role.Name select role.Name).ToArray()
            }).ToArrayAsync(cancellationToken);
        return Ok(new { Items = items, Total = await query.CountAsync(cancellationToken), PageSize = pageSize });
    }

    public sealed record AccessRequest([Required] bool? Locked);

    [HttpPut("/api/admin/users/{id}/access")]
    public async Task<IActionResult> SetAccess(string id, AccessRequest request)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (user.Id == users.GetUserId(User) || await users.IsInRoleAsync(user, "Admin"))
            return Conflict("Управлять доступом администратора через этот экран нельзя.");

        user.LockoutEnabled = true;
        user.LockoutEnd = request.Locked == true ? DateTimeOffset.MaxValue : null;
        user.AccessFailedCount = 0;
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
            return Conflict(new { error = string.Join(" ", result.Errors.Select(error => error.Description)) });
        return Ok(new { user.Id, Locked = request.Locked == true });
    }
}
