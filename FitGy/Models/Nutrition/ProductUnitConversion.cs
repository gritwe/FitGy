namespace FitGy.Models.Nutrition;

public class ProductUnitConversion
{
    public int Id { get; set; }
    public int ProductFoodId { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal GramsPerUnit { get; set; }

    public string? Source { get; set; }

    public bool IsApproximate { get; set; } = true;

    public string? Notes { get; set; }
}
