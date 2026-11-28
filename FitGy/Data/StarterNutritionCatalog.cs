using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FitGy.Data;

public sealed class StarterNutritionCatalog(FitGyDbContext db, IWebHostEnvironment environment)
{
    public async Task<bool> SeedAsync(CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(180942311, 2)", ct);

        var hasProducts = await db.ProductFoods.AnyAsync(ct);
        var hasRecipes = await db.Recepts.AnyAsync(ct);
        if (hasProducts && hasRecipes)
        {
            await transaction.CommitAsync(ct);
            return false;
        }
        if (hasProducts || hasRecipes)
            throw new InvalidOperationException("Справочник заполнен частично. Восстановите его из своей выгрузки или используйте пустую базу.");

        var path = Path.Combine(environment.ContentRootPath, "Data", "Seed", "nutrition-catalog.sql.gz");
        await using var input = File.OpenRead(path);
        await using var unzip = new GZipStream(input, CompressionMode.Decompress);
        using var reader = new StreamReader(unzip);
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = await reader.ReadToEndAsync(ct);
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
}
