namespace Rabbitism.TokenMayCry;

/// <summary>
/// Turns token usage into a completely unscientific but deeply satisfying Stylish Rank.
/// </summary>
public static class StyleScore
{
    private const double CancelPenalty = 30;
    private const double ErrorPenalty = 25;

    public static StyleScoreResult Compute(RoundMetrics m)
    {
        var output = Math.Max(0L, m.OutputTokens);
        var reasoning = Math.Max(0L, m.ReasoningTokens);
        var input = Math.Max(0L, m.InputTokens);
        var cached = Math.Clamp(m.CachedInputTokens, 0L, input);
        var fresh = Math.Max(0L, input - cached);
        var gen = Math.Max(0, m.GenerationSeconds);
        var tps = gen > 0.05 ? output / gen : 0;

        // 1. Output combo: every token is a hit, logarithmic so marathons still feel
        //    within reach of short rounds.
        var combo = 55 * Math.Log10(1 + output / 300.0);

        // 2. Devil Trigger: thinking tokens keep the style meter burning.
        var think = 34 * Math.Log10(1 + reasoning / 200.0);

        // 3. Tempo: 80 -> 320 output tokens per second maps to 0 -> 30 points.
        var tempo = Math.Clamp((tps - 80) / 240.0, 0, 1) * 30;

        // 4. Weapon switching: tool calls (up to 10) and distinct tools (up to 5).
        var tools = Math.Min(m.ToolCallCount, 10) * 4 + Math.Min(m.DistinctToolCount, 5) * 4;

        // 5. Code blocks are the flashy finishers of a reply.
        var code = Math.Min(m.CodeBlockCount, 5) * 4;

        // 6. Extra assistant passes in one round = a longer combo chain.
        var extraCalls = Math.Max(0, m.AssistantMessageCount - 1);
        var multi = Math.Min(extraCalls, 5) * 5;

        // 7. More streamed reasoning / answer spans = more bits of flair.
        var spans = Math.Min(m.SpanCount, 30) * 0.5;

        // 8. Royal Guard: cached input is a free perfect block.
        var cacheRate = input > 0 ? (double)cached / input : 0;
        var cache = 8 * cacheRate + (cacheRate >= 0.98 && input >= 8000 ? 8 : 0);

        // 9. Taking damage: uncached input has to be read from scratch.
        var damage = Math.Min(35, 10 * Math.Log10(1 + fresh / 2000.0));

        var raw = combo + think + tempo + tools + code + multi + spans + cache - damage;
        var multiplier = 1
                         + 0.04 * Math.Min(m.ToolCallCount, 5)
                         + 0.03 * Math.Min(m.CodeBlockCount, 4)
                         + 0.04 * Math.Min(extraCalls, 4)
                         + 0.02 * Math.Min(m.DistinctToolCount, 4);

        var lines = new List<ScoreLine>(12);
        AddLine(lines, "输出连击", combo);
        AddLine(lines, "深度思考", think);
        AddLine(lines, "行云流水", tempo);
        AddLine(lines, "武器切换", tools);
        AddLine(lines, "代码华彩", code);
        AddLine(lines, "连段续接", multi);
        AddLine(lines, "段数如潮", spans);
        AddLine(lines, "无伤格挡", cache);
        AddLine(lines, "破绽", -damage);

        double flatPenalty = 0;
        if (m.IsCanceled)
        {
            flatPenalty -= CancelPenalty;
            lines.Add(new ScoreLine("中途取消", -CancelPenalty));
        }

        if (m.HasError)
        {
            flatPenalty -= ErrorPenalty;
            lines.Add(new ScoreLine("演出事故", -ErrorPenalty));
        }

        // Keep the left panel readable: strongest lines first, at most nine.
        if (lines.Count > 9)
        {
            lines.Sort((a, b) => Math.Abs(b.Value).CompareTo(Math.Abs(a.Value)));
            lines.RemoveRange(9, lines.Count - 9);
        }

        var total = raw * multiplier + flatPenalty;
        var score = (int)Math.Round(Math.Max(0, total), MidpointRounding.AwayFromZero);
        var rank = StyleRanks.FromScore(score);

        var isWhiff = !m.HasUsage
                      || (output == 0 && reasoning == 0 && m.TextLength == 0 && m.ToolCallCount == 0);

        var badges = BuildBadges(m, rank, tps, cacheRate, input, fresh, output, reasoning, isWhiff);

        return new StyleScoreResult
        {
            Rank = rank,
            Score = score,
            RawTotal = raw,
            Multiplier = multiplier,
            TokensPerSecond = tps,
            Lines = lines,
            Badges = badges,
            IsCanceled = m.IsCanceled,
            HasError = m.HasError,
            IsWhiff = isWhiff
        };
    }

    private static void AddLine(List<ScoreLine> lines, string label, double value)
    {
        if (Math.Abs(value) >= 0.5) lines.Add(new ScoreLine(label, value));
    }

    private static List<string> BuildBadges(
        RoundMetrics m,
        StyleRank rank,
        double tps,
        double cacheRate,
        long input,
        long fresh,
        long output,
        long reasoning,
        bool isWhiff)
    {
        var badges = new List<string>(8);
        if (isWhiff) badges.Add("空挥");
        if (m.IsCanceled) badges.Add("中途取消");
        if (m.HasError) badges.Add("演出事故");
        if (cacheRate >= 0.985 && input >= 20000) badges.Add("皇家护卫");
        else if (fresh <= 2000 && output >= 2000) badges.Add("无伤");
        if (reasoning >= 8000) badges.Add("魔人化");
        if (m.ToolCallCount >= 12) badges.Add("工具大师");
        else if (m.DistinctToolCount >= 2) badges.Add("切武器");
        else if (m.ToolCallCount >= 4) badges.Add("武器切换");
        if (tps >= 280) badges.Add("疾风");
        if (m.CodeBlockCount >= 3) badges.Add("代码华彩");
        if (m.AssistantMessageCount >= 3) badges.Add("连段");
        if (output >= 20000) badges.Add("火力全开");
        if (badges.Count == 0 && rank >= StyleRank.A) badges.Add("华丽收场");
        if (badges.Count == 0) badges.Add("普通攻击");
        return badges;
    }
}