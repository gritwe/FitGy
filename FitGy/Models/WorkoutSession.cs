
namespace FitGy.Models;

public class WorkoutSession
{
    public int Id { get; set; }

    public int WorkoutId { get; set; }
    public Workout Workout { get; set; } = null!;

    public DateTime StartedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public string Status { get; set; } = "InProgress";

    // null = старые сессии или ещё не завершённая тренировка.
    // Quick = быстрая отметка, Detailed = выполнение с подробной сессией.
    public string? CompletionMode { get; set; }
}
