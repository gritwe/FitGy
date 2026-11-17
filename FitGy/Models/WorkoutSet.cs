
namespace FitGy.Models;

public class WorkoutSet
{
    public int Id { get; set; }

    // Результат упражнения, к которому относится подход
    public int WorkoutResultId { get; set; }
    public WorkoutResult WorkoutResult { get; set; } = null!;

    // Порядковый номер подхода
    public int SetNumber { get; set; }

    // Фактически выполненные повторения
    public int Repetitions { get; set; }

    // Фактический рабочий вес (необязательный)
    public decimal? Weight { get; set; }

    // Продолжительность подхода (необязательная)
    public int? DurationSeconds { get; set; }

    // Выполнен ли подход
    public bool IsCompleted { get; set; }
}
