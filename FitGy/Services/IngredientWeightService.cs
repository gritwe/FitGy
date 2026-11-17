using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public class IngredientWeightService
{
    private readonly FitGyDbContext _context;
    private Dictionary<(int ProductId, string Unit), FitGy.Models.ProductUnitConversion>? _conversions;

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
        var result = await GetWeightRangeInGramsAsync(
            productFoodId,
            quantity,
            null,
            unit,
            cancellationToken);

        return result?.AverageGrams;
    }


    public record IngredientWeightResult(
        decimal MinGrams,
        decimal MaxGrams,
        decimal AverageGrams,
        bool IsApproximate);

    public async Task<IngredientWeightResult?> GetWeightRangeInGramsAsync(
        int productFoodId,
        decimal? quantity,
        decimal? quantityMax,
        string? unit,
        CancellationToken cancellationToken = default)
    {
        if (quantity is null || quantity <= 0 ||
            string.IsNullOrWhiteSpace(unit))
            return null;

        if (quantityMax.HasValue &&
            quantityMax.Value < quantity.Value)
            return null;

        decimal minQuantity = quantity.Value;
        decimal maxQuantity = quantityMax ?? quantity.Value;

        var normalizedUnit = NormalizeUnit(unit);

        decimal gramsPerUnit;
        bool isApproximate = false;

        if (normalizedUnit == "г")
        {
            gramsPerUnit = 1m;
        }
        else if (normalizedUnit == "кг")
        {
            gramsPerUnit = 1000m;
        }
        else
        {
            _conversions ??= (await _context.ProductUnitConversions.AsNoTracking().ToListAsync(cancellationToken))
                .ToDictionary(x => (x.ProductFoodId, x.Unit));
            var conversion = _conversions.GetValueOrDefault((productFoodId, normalizedUnit));

            if (conversion == null ||
                conversion.GramsPerUnit <= 0)
                return null;

            gramsPerUnit = conversion.GramsPerUnit;
            isApproximate = conversion.IsApproximate;
        }

        var minGrams = minQuantity * gramsPerUnit;
        var maxGrams = maxQuantity * gramsPerUnit;

        return new IngredientWeightResult(
            minGrams,
            maxGrams,
            (minGrams + maxGrams) / 2m,
            isApproximate);
    }


    private static string NormalizeUnit(string unit)
    {
        var normalized = unit.Trim()
            .ToLowerInvariant()
            .Replace('ё', 'е');

        return normalized switch
        {
            // Масса
            "г" or "г." or "гр" or "гр." or
            "грамм" or "грамм." or "граммов" => "г",

            "кг" or "кг." or
            "килограмм" or "килограммов" => "кг",

            // Штуки
            "шт" or "шт." or
            "штука" or "штуки" or "штук" => "шт",

            // Чайные ложки
            "ч.л" or "ч.л." or
            "ч. л" or "ч. л." or
            "ч. ложки" or "чайной ложки" or
            "чайная ложка" or "чайных ложек" => "ч.л.",

            // Столовые ложки
            "ст.л" or "ст.л." or
            "ст. л" or "ст. л." or
            "ст. ложка" or "ст. ложки" or
            "ст. ложки." or "столовые ложки" or
            "столовая ложка" or "столовых ложек" => "ст.л.",

            // Стаканы
            "ст" or "ст." or "стак." or
            "стакан" or "стакана" or "стаканов" => "стакан",

            // Объём
            "мл" or "мл." or
            "миллилитр" or "миллилитров" => "мл",

            "л" or "л." or
            "литр" or "литра" or "литров" => "л",

            // Зубчики
            "зуб." or "зубчик" or
            "зубчика" or "зубчика." or
            "зубчиков" => "зубчик",

            // Прочие
            "пучок." => "пучок",
            "банка." => "банка",

            _ => normalized
        };
    }
}