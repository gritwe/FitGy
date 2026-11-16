using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public class IngredientWeightService
{
    private readonly FitGyDbContext _context;

    public IngredientWeightService(FitGyDbContext context)
    {
        _context = context;
    }

    public async Task<decimal?> GetWeightInGramsAsync(
        int productFoodId,
        decimal? quantity,
        string? unit,
        CancellationToken cancellationToken = default)
    {
        if (quantity is null || quantity <= 0)
            return null;

        if (string.IsNullOrWhiteSpace(unit))
            return null;

        var normalizedUnit = NormalizeUnit(unit);

        // Единицы массы
        if (normalizedUnit is "г" or "гр" or "грамм" or "граммов")
            return quantity.Value;

        if (normalizedUnit is "кг" or "килограмм" or "килограммов")
            return quantity.Value * 1000m;

        // Все остальные единицы требуют коэффициента продукта
        var conversion = await _context.ProductUnitConversions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ProductFoodId == productFoodId
                     && x.Unit == normalizedUnit,
                cancellationToken);

        if (conversion == null)
            return null;

        return quantity.Value * conversion.GramsPerUnit;
    }

    private static string NormalizeUnit(string unit)
    {
        var normalized = unit.Trim().ToLowerInvariant()
            .Replace('ё', 'е');

        return normalized switch
        {
            "г." or "гр." or "гр" or "грамм" or "граммов" => "г",
            "кг." or "килограмм" or "килограммов" => "кг",

            "шт." or "штука" or "штуки" or "штук" => "шт",

            "ч.л" or "ч.л." or "чайная ложка"
                or "чайных ложек" => "ч.л.",

            "ст.л" or "ст.л." or "столовая ложка"
                or "столовых ложек" => "ст.л.",

            "ст." or "стакана" or "стаканов" => "стакан",

            "мл." or "миллилитр" or "миллилитров" => "мл",

            "л." or "литр" or "литров" => "л",

            _ => normalized
        };
    }
}