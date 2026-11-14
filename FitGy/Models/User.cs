using Microsoft.AspNetCore.Identity;

namespace FitGy.Models;

public class User : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public DateOnly BirthDate { get; set; }
    public string Gender { get; set; } = string.Empty;
}
