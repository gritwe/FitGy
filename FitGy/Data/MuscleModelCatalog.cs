using System.Text.Json;

namespace FitGy.Data;

public static class MuscleModelCatalog
{
    public sealed record Part(string ObjectName, string NameRu, string NameLatin,
        string Description, string Group);

    public static async Task<List<Part>> LoadAsync(string webRoot, CancellationToken cancellationToken)
    {
        var path = Path.Combine(webRoot, "data", "muscle-model.json");
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<Part>>(stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken) ?? [];
    }
}
