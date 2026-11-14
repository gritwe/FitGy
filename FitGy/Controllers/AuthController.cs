
using FitGy.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<User> _userManager;

    public AuthController(UserManager<User> userManager)
    {
        _userManager = userManager;
    }

    public record RegisterRequest(
        string FullName,
        DateOnly BirthDate,
        string Gender,
        string Login,
        string Email,
        string Password
    );

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) ||
            string.IsNullOrWhiteSpace(request.Login) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest("Заполните обязательные поля.");
        }

        var user = new User
        {
            FullName = request.FullName,
            BirthDate = request.BirthDate,
            Gender = request.Gender,
            UserName = request.Login,
            Email = request.Email
        };

        var result = await _userManager.CreateAsync(
            user, request.Password);

        if (!result.Succeeded)
        {
            return BadRequest(
                result.Errors.Select(e => e.Description));
        }

        var roleResult = await _userManager.AddToRoleAsync(
            user, "Client");

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            return StatusCode(
                500, "Не удалось назначить роль пользователя.");
        }

        return Ok(new
        {
            message = "Пользователь успешно зарегистрирован",
            userId = user.Id
        });
    }
}
