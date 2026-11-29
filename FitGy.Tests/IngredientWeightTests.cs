using FitGy.Data;
using FitGy.Services;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace FitGy.Tests;

public class IngredientWeightTests
{
    [TestCase(" гр. ", 150)]
    [TestCase("кг.", 150000)]
    public async Task RangeUsesBothQuantities(string unit, int average)
    {
        await using var context = new FitGyDbContext(new DbContextOptions<FitGyDbContext>());
        var service = new IngredientWeightService(context);

        var result = await service.GetAverageWeightInGramsAsync(1, 100, 200, unit);

        Assert.That(result, Is.EqualTo(average));
    }

    [Test]
    public async Task ReversedRangeCannotBeCalculated()
    {
        await using var context = new FitGyDbContext(new DbContextOptions<FitGyDbContext>());
        var service = new IngredientWeightService(context);

        Assert.That(await service.GetAverageWeightInGramsAsync(1, 200, 100, "г"), Is.Null);
    }
}
