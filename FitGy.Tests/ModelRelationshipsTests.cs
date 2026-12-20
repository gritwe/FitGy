using FitGy.Data;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace FitGy.Tests;

public class ModelRelationshipsTests
{
    [Test]
    [Category("Defense")]
    public void FitGyEntitiesUseForeignKeysWithoutNavigationProperties()
    {
        var options = new DbContextOptionsBuilder<FitGyDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused").Options;
        using var context = new FitGyDbContext(options);

        var navigations = context.Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Namespace?.StartsWith("FitGy.Models", StringComparison.Ordinal) == true)
            .SelectMany(entity => entity.GetNavigations().Select(navigation => $"{entity.ClrType.Name}.{navigation.Name}")
                .Concat(entity.GetSkipNavigations().Select(navigation => $"{entity.ClrType.Name}.{navigation.Name}")))
            .ToArray();

        Assert.That(navigations, Is.Empty);
    }
}
