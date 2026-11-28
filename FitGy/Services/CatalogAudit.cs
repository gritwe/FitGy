using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using FitGy.Models.Nutrition;

namespace FitGy.Services;

public class CatalogAudit(FitGyDbContext context, RecipeNutritionService nutrition)
{
    public async Task<object> PrepareAsync(CancellationToken ct = default)
    {
        var recipes = await context.Recepts.Include(recipe => recipe.Ingredients)
            .ThenInclude(ingredient => ingredient.ProductFood).OrderBy(recipe => recipe.Id).ToListAsync(ct);
        var stored = await context.RecipeNutritionCalculations.ToDictionaryAsync(row => row.ReceptId, ct);
        var complete = 0;
        var estimated = 0;
        var candidates = 0;
        var excluded = new List<object>();
        foreach (var recipe in recipes)
        {
            var result = await nutrition.CalculateAsync(recipe, ct);
            if (!stored.TryGetValue(recipe.Id, out var row))
            {
                row = new RecipeNutritionCalculation { ReceptId = recipe.Id };
                context.RecipeNutritionCalculations.Add(row);
            }
            row.Calories = result.CalculatedTotal.Calories;
            row.Proteins = result.CalculatedTotal.Proteins;
            row.Fats = result.CalculatedTotal.Fats;
            row.Carbohydrates = result.CalculatedTotal.Carbohydrates;
            row.TotalIngredients = result.TotalIngredients;
            row.CalculatedIngredients = result.CalculatedIngredients;
            row.Status = result.Status;
            row.MissingIngredientsJson = result.MissingIngredients.Count == 0 ? null :
                JsonSerializer.Serialize(result.MissingIngredients);
            row.CalculatedAtUtc = DateTime.UtcNow;
            row.IsStale = false;
            if (result.Status == "Complete") complete++;
            if (result.IsApproximate) estimated++;
            if (CatalogPreparation.Prepare(recipe, result, new NutritionSettings()) != null) candidates++;
            else excluded.Add(new { recipe.Id, recipe.Name, reason = result.Status != "Complete" ?
                "Неполный расчёт" : "Не является самостоятельным приёмом пищи или нет пищевой ценности" });
        }
        await context.SaveChangesAsync(ct);
        var products = await context.ProductFoods.AsNoTracking().ToListAsync(ct);
        return new
        {
            recipes = recipes.Count, complete, approximateWeightRecipes = estimated, calculatedCandidates = candidates,
            products = products.Count,
            zeroNutritionProducts = products.Where(p => p.Calories == 0 && p.Proteins == 0 &&
                p.Fats == 0 && p.Carbohydrates == 0).Select(p => new { p.Id, p.Name }),
            excluded,
            assumptions = "Порции импорта расчётные по массе ингредиентов. Выход после готовки неизвестен. Аллергены и ограничения требуют подтверждённой разметки."
        };
    }
}
