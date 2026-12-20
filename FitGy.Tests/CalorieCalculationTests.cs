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
    [Category("Defense")]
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

    [TestCase(16, null, 16)]
    [TestCase(81, 80, null)]
    public void UsesBirthdayCutoff(int birthdayAge, int? ageBefore, int? ageOnBirthday)
    {
        var profile = Profile();
        var account = Account();
        var birthday = Date.AddDays(1);
        account.BirthDate = birthday.AddYears(-birthdayAge);

        Assert.That(_calculator.TryCalculate(profile, account, "maintenance", date: Date).Value?.Age,
            Is.EqualTo(ageBefore));
        Assert.That(_calculator.TryCalculate(profile, account, "maintenance", date: birthday).Value?.Age,
            Is.EqualTo(ageOnBirthday));
    }

    private static ProfileUser Profile() => new()
    {
        Height = 176,
        Weight = 75,
        TrainingFrequency = 4
    };

    private static User Account() => new() { BirthDate = new DateOnly(1996, 1, 1), Gender = "мужской" };
}
