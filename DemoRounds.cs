namespace Rabbitism.TokenMayCry;

/// <summary>
/// Deterministic fake rounds used by the developer preview carousel (--dev-host) and by ScoreLab.
/// One sample per rank, in ascending order.
/// </summary>
public static class DemoRounds
{
    public static readonly StyleRank[] ExpectedRanks =
    [
        StyleRank.D, StyleRank.C, StyleRank.B, StyleRank.A, StyleRank.S, StyleRank.SS, StyleRank.SSS
    ];

    public static RoundMetrics Create(int index)
    {
        var now = DateTimeOffset.Now;
        return (index % 7) switch
        {
            0 => Make(StyleRank.D, now, input: 18_000, cached: 15_000, output: 180, reasoning: 40,
                seconds: 2.0, calls: 1, spans: 3, tools: 0, kinds: 0, code: 0, text: 120),
            1 => Make(StyleRank.C, now, input: 22_000, cached: 20_000, output: 900, reasoning: 260,
                seconds: 6.0, calls: 1, spans: 8, tools: 1, kinds: 1, code: 0, text: 720),
            2 => Make(StyleRank.B, now, input: 60_000, cached: 56_000, output: 2_400, reasoning: 1_100,
                seconds: 12.0, calls: 2, spans: 14, tools: 4, kinds: 2, code: 1, text: 2_300),
            3 => Make(StyleRank.A, now, input: 180_000, cached: 175_000, output: 5_200, reasoning: 2_400,
                seconds: 22.0, calls: 2, spans: 24, tools: 5, kinds: 3, code: 2, text: 6_400),
            4 => Make(StyleRank.S, now, input: 260_000, cached: 248_000, output: 8_500, reasoning: 4_200,
                seconds: 32.0, calls: 2, spans: 34, tools: 7, kinds: 3, code: 2, text: 11_800),
            5 => Make(StyleRank.SS, now, input: 400_000, cached: 388_000, output: 14_000, reasoning: 7_000,
                seconds: 48.0, calls: 3, spans: 52, tools: 9, kinds: 4, code: 3, text: 22_500),
            _ => Make(StyleRank.SSS, now, input: 800_000, cached: 790_000, output: 32_000, reasoning: 18_000,
                seconds: 100.0, calls: 6, spans: 90, tools: 22, kinds: 6, code: 6, text: 51_000)
        };
    }

    private static RoundMetrics Make(
        StyleRank rank,
        DateTimeOffset now,
        long input,
        long cached,
        long output,
        long reasoning,
        double seconds,
        int calls,
        int spans,
        int tools,
        int kinds,
        int code,
        int text) => new()
    {
        ChatId = Guid.Empty,
        AssistantNodeId = Guid.Empty,
        StartedAt = now - TimeSpan.FromSeconds(seconds + 2),
        FinishedAt = now,
        InputTokens = input,
        CachedInputTokens = cached,
        OutputTokens = output,
        ReasoningTokens = reasoning,
        TotalTokens = input + output,
        HasUsage = true,
        HasCachedInputCount = true,
        GenerationSeconds = seconds,
        AssistantMessageCount = calls,
        SpanCount = spans,
        ReasoningSpanCount = Math.Max(1, spans / 3),
        ToolCallCount = tools,
        DistinctToolCount = kinds,
        CodeBlockCount = code,
        TextLength = text,
        IsCanceled = false,
        HasError = false
    };
}