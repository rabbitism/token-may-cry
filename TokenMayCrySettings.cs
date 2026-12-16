using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rabbitism.TokenMayCry;

public enum RevealStyle
{
    Magical = 0,
    Dmc = 1
}

internal sealed class TokenMayCrySettings
{
    public string Style { get; set; } = "magic";

    [JsonIgnore]
    public RevealStyle ResolvedStyle =>
        string.Equals(Normalize(Style), "dmc", StringComparison.Ordinal) ? RevealStyle.Dmc : RevealStyle.Magical;

    public void SetStyle(string? value) => Style = Normalize(value);

    public static string Normalize(string? value) =>
        string.Equals(value?.Trim(), "dmc", StringComparison.OrdinalIgnoreCase) ? "dmc" : "magic";
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TokenMayCrySettings))]
internal partial class TokenMayCrySettingsJsonContext : JsonSerializerContext
{
}

internal static class TokenMayCrySettingsStore
{
    private const string FileName = "settings.json";

    public static TokenMayCrySettings Load(string dataDirectory)
    {
        try
        {
            var path = Path.Combine(dataDirectory, FileName);
            if (!File.Exists(path)) return new TokenMayCrySettings();
            var json = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize(json, TokenMayCrySettingsJsonContext.Default.TokenMayCrySettings)
                           ?? new TokenMayCrySettings();
            settings.SetStyle(settings.Style);
            return settings;
        }
        catch
        {
            return new TokenMayCrySettings();
        }
    }

    public static void Save(string dataDirectory, TokenMayCrySettings settings)
    {
        try
        {
            Directory.CreateDirectory(dataDirectory);
            var path = Path.Combine(dataDirectory, FileName);
            var json = JsonSerializer.Serialize(settings, TokenMayCrySettingsJsonContext.Default.TokenMayCrySettings);
            File.WriteAllText(path, json);
        }
        catch
        {
            // Settings persistence must never break a chat round.
        }
    }
}