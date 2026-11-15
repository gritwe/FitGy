namespace FitGy.Models;

public class MealItem
{
    public int Id { get; set; }
    public decimal Quantity { get; set; }

    public int MealId { get; set; }
    public Meal Meal { get; set; } = null!;

    public int ProductFoodId { get; set; }
    public ProductFood ProductFood { get; set; } = null!;
}