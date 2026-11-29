using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public class ProductFoodRequest
{
    [Required(ErrorMessage = "Укажите название продукта")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите категорию продукта")]
    public string Category { get; set; } = string.Empty;

    [Range(0, 900, ErrorMessage = "Калорийность должна быть от 0 до 900 ккал")]
    public decimal Calories { get; set; }

    [Range(0, 100, ErrorMessage = "Количество белков должно быть от 0 до 100 г")]
    public decimal Proteins { get; set; }

    [Range(0, 100, ErrorMessage = "Количество жиров должно быть от 0 до 100 г")]
    public decimal Fats { get; set; }

    [Range(0, 100, ErrorMessage = "Количество углеводов должно быть от 0 до 100 г")]
    public decimal Carbohydrates { get; set; }
}