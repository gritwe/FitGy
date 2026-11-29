using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public class NutritionSettingsRequest
{
    [Required, StringLength(32)]
    public string Goal { get; set; } = string.Empty;

    [Required, StringLength(32)]
    public string ActivityLevel { get; set; } = string.Empty;

    [MaxLength(200)]
    public int[]? PreferredProductIds { get; set; }

    [MaxLength(200)]
    public int[]? ExcludedProductIds { get; set; }
}