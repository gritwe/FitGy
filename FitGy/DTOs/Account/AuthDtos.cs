namespace FitGy.DTOs;

public record RegisterRequest(
    string FullName,
    DateOnly BirthDate,
    string Gender,
    string Login,
    string Email,
    string Password
);

public record LoginRequest(
    string Login,
    string Password
);
