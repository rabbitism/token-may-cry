using Rabbitism.TokenMayCry;

var failures = new List<string>();

void Check(bool condition, string message)
{
    if (!condition) failures.Add(message);
}

// --- Rank thresholds -------------------------------------------------------
Check(StyleRanks.FromScore(0) == StyleRank.D, "0 should be D");
Check(StyleRanks.FromScore(64) == StyleRank.D, "64 should be D");
Check(StyleRanks.FromScore(65) == StyleRank.C, "65 should be C");
Check(StyleRanks.FromScore(129) == StyleRank.C, "129 should be C");
Check(StyleRanks.FromScore(130) == StyleRank.B, "130 should be B");
Check(StyleRanks.FromScore(200) == StyleRank.A, "200 should be A");
Check(StyleRanks.FromScore(275) == StyleRank.S, "275 should be S");
Check(StyleRanks.FromScore(350) == StyleRank.SS, "350 should be SS");
Check(StyleRanks.FromScore(425) == StyleRank.SSS, "425 should be SSS");
Check(StyleRanks.FromScore(9999) == StyleRank.SSS, "9999 should be SSS");

// --- Demo presets should land on their intended ranks ----------------------
Console.WriteLine("Demo presets:");
Console.WriteLine("  rank  score   raw   x     tps   seconds  badges");
for (var i = 0; i < DemoRounds.ExpectedRanks.Length; i++)
{
    var metrics = DemoRounds.Create(i);
    var result = StyleScore.Compute(metrics);
    var expected = DemoRounds.ExpectedRanks[i];
    Check(result.Rank == expected, $"demo #{i} expected {expected} but got {result.Rank} ({result.Score})");
    Console.WriteLine($"  {StyleRanks.Key(result.Rank),-4}  {result.Score,5}  {result.RawTotal,5:F1}  x{result.Multiplier:F2}  {result.TokensPerSecond,5:F0}  {metrics.GenerationSeconds,6:F1}  {string.Join(" / ", result.Badges)}");
}

// --- Monotonicity / sanity checks -----------------------------------------
var moreOutput = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 10_000, reasoning: 4_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2)).Score;
var lessOutput = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 3_000, reasoning: 4_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2)).Score;
Check(moreOutput > lessOutput, $"more output should score higher ({moreOutput} vs {lessOutput})");

var moreThink = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 12_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2)).Score;
var lessThink = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 500, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2)).Score;
Check(moreThink > lessThink, $"more reasoning should score higher ({moreThink} vs {lessThink})");

var moreCache = StyleScore.Compute(Factory(input: 100_000, cached: 99_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2)).Score;
var lessCache = StyleScore.Compute(Factory(input: 100_000, cached: 50_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2)).Score;
Check(moreCache > lessCache, $"more cache hit should score higher ({moreCache} vs {lessCache})");

var moreTools = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 10, kinds: 4, code: 2)).Score;
var fewerTools = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 1, kinds: 1, code: 2)).Score;
Check(moreTools > fewerTools, $"more tools should score higher ({moreTools} vs {fewerTools})");

var noTools = StyleScore.Compute(Factory(input: 60_000, cached: 58_000, output: 4_000, reasoning: 2_000, seconds: 20, calls: 1, spans: 12, tools: 0, kinds: 0, code: 0));
Check(noTools.Score > 0 && noTools.Rank >= StyleRank.C, $"ordinary decent round should be at least C (got {noTools.Rank} {noTools.Score})");
Check(noTools.Lines.All(l => !double.IsNaN(l.Value) && !double.IsInfinity(l.Value)), "no NaN/Infinity lines");

var canceled = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2, canceled: true));
var normal = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2));
Check(canceled.Score == Math.Max(0, normal.Score - 30), $"cancel penalty mismatch ({canceled.Score} vs {normal.Score})");
Check(canceled.Badges.Contains("中途取消"), "canceled badge missing");

var errored = StyleScore.Compute(Factory(input: 100_000, cached: 98_000, output: 6_000, reasoning: 3_000, seconds: 30, calls: 2, spans: 30, tools: 6, kinds: 3, code: 2, error: true));
Check(errored.Score == Math.Max(0, normal.Score - 25), $"error penalty mismatch ({errored.Score} vs {normal.Score})");
Check(errored.Badges.Contains("演出事故"), "error badge missing");

var whiff = StyleScore.Compute(Factory(input: 0, cached: 0, output: 0, reasoning: 0, seconds: 0, calls: 1, spans: 0, tools: 0, kinds: 0, code: 0, hasUsage: false));
Check(whiff.Score == 0 && whiff.Rank == StyleRank.D && whiff.IsWhiff, "empty round should be a D whiff");
Check(whiff.Badges.Contains("空挥"), "whiff badge missing");

Console.WriteLine(failures.Count == 0 ? "ALL CHECKS PASSED" : $"FAILED ({failures.Count}):\n - " + string.Join("\n - ", failures));
return failures.Count == 0 ? 0 : 1;

static RoundMetrics Factory(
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
    bool canceled = false,
    bool error = false,
    bool hasUsage = true)
{
    var now = DateTimeOffset.Now;
    return new RoundMetrics
    {
        ChatId = Guid.Empty,
        AssistantNodeId = Guid.Empty,
        StartedAt = now.AddSeconds(-(seconds + 1)),
        FinishedAt = now,
        InputTokens = input,
        CachedInputTokens = cached,
        OutputTokens = output,
        ReasoningTokens = reasoning,
        TotalTokens = input + output,
        HasUsage = hasUsage,
        HasCachedInputCount = input > 0,
        GenerationSeconds = seconds,
        AssistantMessageCount = calls,
        SpanCount = spans,
        ReasoningSpanCount = spans / 3,
        ToolCallCount = tools,
        DistinctToolCount = kinds,
        CodeBlockCount = code,
        TextLength = output > 0 ? (int)output * 3 : 0,
        IsCanceled = canceled,
        HasError = error
    };
}