using FitGy.Data;
using FitGy.Services;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace FitGy.Tests;

public class IngredientWeightTests
{
    [TestCase(" гр. ", 100, 200, 150)]
    [TestCase("кг.", 100000, 200000, 150000)]
    public async Task RangeUsesBothQuantities(string unit, int min, int max, int average)
    {
        await using var context = new FitGyDbContext(new DbContextOptions<FitGyDbContext>());
        var service = new IngredientWeightService(context);

        var result = await service.GetWeightRangeInGramsAsync(1, 100, 200, unit);

        Assert.That(result, Is.EqualTo(new IngredientWeightService.IngredientWeightResult(
            min, max, average, false)));
    }

    [Test]
    public async Task ReversedRangeCannotBeCalculated()
    {
        await using var context = new FitGyDbContext(new DbContextOptions<FitGyDbContext>());
        var service = new IngredientWeightService(context);

        Assert.That(await service.GetWeightRangeInGramsAsync(1, 200, 100, "г"), Is.Null);
    }
}
