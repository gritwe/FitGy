using FitGy.Models;
using FitGy.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.ComponentModel.DataAnnotations;
using System.Net.Mail;

namespace FitGy.Controllers;

[ApiController]
[Route("api/auth")]
public class AccountRecoveryController(
    UserManager<User> users,
    AccountEmail email,
    ILogger<AccountRecoveryController> logger) : ControllerBase
{
    public record EmailRequest([Required, EmailAddress, StringLength(254)] string Email);
    public record VerifyEmailRequest(
        [Required, EmailAddress, StringLength(254)] string Email,
        [Required, StringLength(4096)] string Token);
    public record ResetPasswordRequest(
        [Required, EmailAddress, StringLength(254)] string Email,
        [Required, StringLength(4096)] string Token,
        [Required, StringLength(256, MinimumLength = 8)] string Password);

    [HttpPost("request-email-confirmation")]
    public Task<IActionResult> RequestEmailConfirmation(EmailRequest request, CancellationToken cancellationToken) =>
        SendIfEligibleAsync(request.Email, confirmEmail: true, cancellationToken);

    [HttpPost("forgot-password")]
    public Task<IActionResult> ForgotPassword(EmailRequest request, CancellationToken cancellationToken) =>
        SendIfEligibleAsync(request.Email, confirmEmail: false, cancellationToken);

    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(VerifyEmailRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user == null || !(await users.ConfirmEmailAsync(user, request.Token)).Succeeded)
            return BadRequest("Ссылка недействительна или её срок истёк.");

        return NoContent();
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user == null || !await users.IsEmailConfirmedAsync(user))
            return BadRequest("Ссылка недействительна или её срок истёк.");

        var result = await users.ResetPasswordAsync(user, request.Token, request.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                return BadRequest("Ссылка недействительна или её срок истёк.");

            return BadRequest(result.Errors.Select(error => error.Description));
        }

        await users.ResetAccessFailedCountAsync(user);
        if (await users.GetLockoutEnabledAsync(user) &&
            await users.GetLockoutEndDateAsync(user) != DateTimeOffset.MaxValue)
            await users.SetLockoutEndDateAsync(user, null);

        return NoContent();
    }

    [Authorize]
    [HttpPost("request-email-change")]
    public async Task<IActionResult> RequestEmailChange(EmailRequest request, CancellationToken cancellationToken)
    {
        if (!email.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Сервис писем недоступен.");

        var user = await users.GetUserAsync(User);
        if (user == null)
            return Unauthorized();

        var newAddress = request.Email.Trim();
        var existing = await users.FindByEmailAsync(newAddress);
        if (existing == null)
        {
            var token = await users.GenerateChangeEmailTokenAsync(user, newAddress);
            try
            {
                await email.SendAsync(newAddress, "Изменение адреса FitGy", "change-email", token, cancellationToken);
            }
            catch (SmtpException)
            {
                logger.LogWarning("Не удалось отправить письмо аккаунта FitGy по SMTP.");
            }
        }

        return Accepted(new { message = "Если для адреса доступна операция, мы отправим письмо." });
    }

    [Authorize]
    [HttpPost("change-email")]
    public async Task<IActionResult> ChangeEmail(VerifyEmailRequest request, [FromServices] SignInManager<User> signIn)
    {
        var user = await users.GetUserAsync(User);
        if (user == null)
            return Unauthorized();

        IdentityResult result;
        try { result = await users.ChangeEmailAsync(user, request.Email.Trim(), request.Token); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "EmailIndex" })
        {
            return Conflict("Адрес электронной почты уже занят.");
        }
        if (!result.Succeeded)
            return BadRequest("Ссылка недействительна, её срок истёк или адрес занят.");

        await signIn.RefreshSignInAsync(user);
        return NoContent();
    }

    private async Task<IActionResult> SendIfEligibleAsync(
        string address, bool confirmEmail, CancellationToken cancellationToken)
    {
        if (!email.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Сервис писем недоступен.");

        var user = await users.FindByEmailAsync(address.Trim());
        if (user?.Email is string recipient && await users.IsEmailConfirmedAsync(user) != confirmEmail)
        {
            var token = confirmEmail
                ? await users.GenerateEmailConfirmationTokenAsync(user)
                : await users.GeneratePasswordResetTokenAsync(user);

            try
            {
                await email.SendAsync(recipient,
                    confirmEmail ? "Подтверждение почты FitGy" : "Восстановление пароля FitGy",
                    confirmEmail ? "confirm-email" : "reset-password", token, cancellationToken);
            }
            catch (SmtpException)
            {
                logger.LogWarning("Не удалось отправить письмо аккаунта FitGy по SMTP.");
            }
        }

        return Accepted(new { message = "Если для адреса доступна операция, мы отправим письмо." });
    }
}
