namespace Rabbitism.TokenMayCry;

/// <summary>
/// Raw, UI-independent metrics collected from one completed chat round (one user prompt
/// plus every assistant pass / tool call produced in response to it).
/// </summary>
public sealed class RoundMetrics
{
    public Guid ChatId { get; init; }
    public Guid AssistantNodeId { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset FinishedAt { get; init; }

    public long InputTokens { get; init; }
    public long CachedInputTokens { get; init; }
    public long OutputTokens { get; init; }
    public long ReasoningTokens { get; init; }
    public long TotalTokens { get; init; }
    public bool HasUsage { get; init; }
    public bool HasCachedInputCount { get; init; }

    public double GenerationSeconds { get; init; }
    public int AssistantMessageCount { get; init; }
    public int SpanCount { get; init; }
    public int ReasoningSpanCount { get; init; }
    public int ToolCallCount { get; init; }
    public int DistinctToolCount { get; init; }
    public int CodeBlockCount { get; init; }
    public int TextLength { get; init; }

    public bool IsCanceled { get; init; }
    public bool HasError { get; init; }

    public long FreshInputTokens => Math.Max(0, InputTokens - CachedInputTokens);
    public double WallSeconds => Math.Max(0, (FinishedAt - StartedAt).TotalSeconds);
    public double TokensPerSecond => GenerationSeconds > 0.05 ? OutputTokens / GenerationSeconds : 0;
}

/// <summary>One line of the "Style Breakdown" panel.</summary>
public readonly record struct ScoreLine(string Label, double Value);

public sealed class StyleScoreResult
{
    public required StyleRank Rank { get; init; }
    public required int Score { get; init; }
    public required double RawTotal { get; init; }
    public required double Multiplier { get; init; }
    public required double TokensPerSecond { get; init; }
    public required IReadOnlyList<ScoreLine> Lines { get; init; }
    public required IReadOnlyList<string> Badges { get; init; }
    public required bool IsCanceled { get; init; }
    public required bool HasError { get; init; }
    public required bool IsWhiff { get; init; }
}

/// <summary>Everything the animated reveal control needs to put on screen.</summary>
public sealed class ScorePresentation
{
    public required StyleScoreResult Result { get; init; }
    public required string MissionText { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required IReadOnlyList<StyleRank> History { get; init; }
    public required bool IsNewRecord { get; init; }
    public required int BestScore { get; init; }
    public required int Streak { get; init; }
    public required double GenerationSeconds { get; init; }
    public required int AssistantMessageCount { get; init; }
    public required int ToolCallCount { get; init; }
    public required long InputTokens { get; init; }
    public required long OutputTokens { get; init; }
}