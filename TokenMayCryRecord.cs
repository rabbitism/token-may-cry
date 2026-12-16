using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rabbitism.TokenMayCry;

/// <summary>Small local record persisted in the mod's DataDirectory.</summary>
internal sealed class TokenMayCryRecord
{
    public int BestScore { get; set; }
    public string BestRank { get; set; } = "D";
    public int TotalRounds { get; set; }
    public int Streak { get; set; }
    public List<string> RecentRanks { get; set; } = [];
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(TokenMayCryRecord))]
internal partial class TokenMayCryJsonContext : JsonSerializerContext
{
}

internal static class TokenMayCryRecordStore
{
    private const string FileName = "record.json";

    public static TokenMayCryRecord Load(string dataDirectory)
    {
        try
        {
            var path = Path.Combine(dataDirectory, FileName);
            if (!File.Exists(path)) return new TokenMayCryRecord();
            var json = File.ReadAllText(path);
            var record = JsonSerializer.Deserialize(json, TokenMayCryJsonContext.Default.TokenMayCryRecord);
            if (record is null) return new TokenMayCryRecord();
            record.BestScore = Math.Max(0, record.BestScore);
            record.TotalRounds = Math.Max(0, record.TotalRounds);
            record.Streak = Math.Max(0, record.Streak);
            record.BestRank = string.IsNullOrWhiteSpace(record.BestRank) ? "D" : record.BestRank;
            record.RecentRanks ??= [];
            if (record.RecentRanks.Count > 8) record.RecentRanks.RemoveRange(8, record.RecentRanks.Count - 8);
            return record;
        }
        catch
        {
            return new TokenMayCryRecord();
        }
    }

    public static void Save(string dataDirectory, TokenMayCryRecord record)
    {
        try
        {
            Directory.CreateDirectory(dataDirectory);
            var path = Path.Combine(dataDirectory, FileName);
            var json = JsonSerializer.Serialize(record, TokenMayCryJsonContext.Default.TokenMayCryRecord);
            File.WriteAllText(path, json);
        }
        catch
        {
            // A broken high-score file must never break a chat round.
        }
    }
}