namespace FitGy.DTOs
{
    public class CalorieCalculationResult
    {
        public int Age { get; set; }

        public decimal Bmr { get; set; }

        public decimal ActivityFactor { get; set; }

        public int MaintenanceCalories { get; set; }

        public int DailyCalories { get; set; }

        public int Proteins { get; set; }

        public int Fats { get; set; }

        public int Carbohydrates { get; set; }
    }
}
