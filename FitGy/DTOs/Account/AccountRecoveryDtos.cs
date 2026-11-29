using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public record EmailRequest([Required, EmailAddress, StringLength(254)] string Email);

public record VerifyEmailRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(4096)] string Token);

public record ResetPasswordRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(4096)] string Token,
    [Required, StringLength(256, MinimumLength = 8)] string Password);
