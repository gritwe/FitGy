namespace FitGy.Models.Nutrition;

public class RecipePlanningReview
{
    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;
    public string[] MealTypes { get; set; } = [];
    public string[] PresentAllergens { get; set; } = [];
    public string[] VerifiedAbsentAllergens { get; set; } = [];
    public string[] VerifiedRestrictions { get; set; } = [];
    public decimal CookedYieldGrams { get; set; }
    public string Evidence { get; set; } = string.Empty;
    public string Fingerprint { get; set; } = string.Empty;
    public DateTime ReviewedAtUtc { get; set; }
    public string ReviewedBy { get; set; } = string.Empty;
}
