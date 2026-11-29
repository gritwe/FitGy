namespace FitGy.DTOs;

public class CreateMealItemRequest
{
    public decimal Quantity { get; set; }
    public int MealId { get; set; }
    public int? ProductFoodId { get; set; }
    public int? ReceptId { get; set; }
}
