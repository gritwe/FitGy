using FitGy.Models;
using FitGy.Services;
using NUnit.Framework;

namespace FitGy.Tests;

public class CalorieCalculationTests
{
    private readonly CalorieCalculationService _calculator = new();
    private static readonly DateOnly Date = new(2026, 11, 17);

    [TestCase("maintenance", 2046)]
    [TestCase("loss", 1739)]
    [TestCase("gain", 2251)]
    public void UsesExplicitActivityAndAppliesGoal(string goal, int calories)
    {
        var (result, error) = _calculator.TryCalculate(Profile(), Account(), goal, "sedentary", Date);

        Assert.That(error, Is.Null);
        Assert.That(result!.DailyCalories, Is.EqualTo(calories));
        Assert.That(result.ActivityFactor, Is.EqualTo(1.2m));
    }

    [Test]
    public void UsesTrainingFrequencyForExistingProfiles()
    {
        var (result, error) = _calculator.TryCalculate(Profile(), Account(), "maintenance", date: Date);

        Assert.That(error, Is.Null);
        Assert.That(result!.ActivityFactor, Is.EqualTo(1.55m));
    }

    [TestCase("unknown", "training-frequency")]
    [TestCase("maintenance", "unknown")]
    public void RejectsUnknownSettings(string goal, string activity)
    {
        var (result, error) = _calculator.TryCalculate(Profile(), Account(), goal, activity, Date);
        Assert.That(result, Is.Null);
        Assert.That(error, Is.Not.Null);
    }

    [Test]
    public void UsesBirthdayCutoff()
    {
        var profile = Profile();
        var account = Account();
        account.BirthDate = new DateOnly(2008, 11, 18);

        Assert.That(_calculator.TryCalculate(profile, account, "maintenance", date: Date).Value, Is.Null);
        Assert.That(_calculator.TryCalculate(profile, account, "maintenance", date: Date.AddDays(1)).Value!.Age,
            Is.EqualTo(18));
    }

    private static ProfileUser Profile() => new()
    {
        Height = 176,
        Weight = 75,
        TrainingFrequency = 4
    };

    private static User Account() => new() { BirthDate = new DateOnly(1996, 1, 1), Gender = "мужской" };
}
