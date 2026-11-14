
using FitGy.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Antiforgery;

namespace FitGy.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{


    private readonly UserManager<User> _userManager;
    private readonly SignInManager<User> _signInManager;
    private readonly IAntiforgery _antiforgery;

    public AuthController(
        UserManager<User> userManager,
        SignInManager<User> signInManager,
        IAntiforgery antiforgery)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _antiforgery = antiforgery;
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


    public record LoginRequest(
        string Login,
        string Password
    );

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Login) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest("Введите логин и пароль.");
        }

        var result = await _signInManager.PasswordSignInAsync(
            request.Login,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: false
        );

        if (!result.Succeeded)
        {
            return Unauthorized("Неверный логин или пароль.");
        }

        return Ok(new
        {
            message = "Вход выполнен успешно"
        });
    }




    [HttpPost("logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return Ok(new
        {
            message = "Выход выполнен успешно"
        });
    }


    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        return Ok(new
        {
            login = User.Identity?.Name,
            isAuthenticated = User.Identity?.IsAuthenticated
        });
    }


    [HttpGet("csrf-token")]
    [Authorize]
    public IActionResult GetCsrfToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);

        Response.Headers.CacheControl = "no-store";

        return Ok(new
        {
            csrfToken = tokens.RequestToken
        });
    }



}
