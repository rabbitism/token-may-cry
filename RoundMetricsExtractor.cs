using System.Collections.Immutable;
using System.Text;
using Everywhere.Chat;

namespace Rabbitism.TokenMayCry;

/// <summary>
/// Reads the current chat path through public chat models and folds the latest round
/// (the messages after the most recent user prompt) into <see cref="RoundMetrics"/>.
/// </summary>
internal static class RoundMetricsExtractor
{
    private const int MaxTextLength = 2_000_000;
    private const int MaxSpansPerMessage = 4_000;

    public static RoundMetrics? TryExtract(ChatContext context)
    {
        try
        {
            return ExtractCore(context);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Cheap check used while polling: is the final selected node a finished assistant turn?</summary>
    public static bool TryGetTrailingAssistant(ChatContext context, out Guid nodeId, out DateTimeOffset finishedAt)
    {
        nodeId = default;
        finishedAt = default;
        try
        {
            var nodes = context.Data.SelectedNodes;
            if (nodes.Count == 0) return false;
            var node = nodes[^1];
            if (node.MessageKind != ChatMessageKind.Assistant) return false;
            if (!node.IsMessageLoaded) return false;
            if (node.Message is not AssistantChatMessage message) return false;
            if (message.FinishedAt == default) return false;
            nodeId = node.Id;
            finishedAt = message.FinishedAt;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Returns the newest completed assistant node on the current path (used for baselining).</summary>
    public static Guid? TryGetLastAssistantId(ChatContext context)
    {
        try
        {
            var nodes = context.Data.SelectedNodes;
            for (var i = nodes.Count - 1; i >= 0; i--)
            {
                var node = nodes[i];
                if (node.MessageKind != ChatMessageKind.Assistant) continue;
                if (!node.IsMessageLoaded) continue;
                if (node.Message is AssistantChatMessage { FinishedAt: var finishedAt } && finishedAt != default)
                {
                    return node.Id;
                }
            }
        }
        catch
        {
            // The graph can be mutated while we walk it; skip this tick.
        }

        return null;
    }

    private static RoundMetrics? ExtractCore(ChatContext context)
    {
        var data = context.Data;
        var nodes = data.SelectedNodes;
        if (nodes.Count < 2) return null;

        var lastUserIndex = -1;
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            if (nodes[i].MessageKind == ChatMessageKind.User)
            {
                lastUserIndex = i;
                break;
            }
        }

        if (lastUserIndex < 0) return null;

        long input = 0, cached = 0, output = 0, reasoning = 0, total = 0;
        var hasUsage = false;
        var hasCached = false;
        var generationSeconds = 0.0;
        var assistantCount = 0;
        var spanCount = 0;
        var reasoningSpanCount = 0;
        var toolCallCount = 0;
        var toolNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var text = new StringBuilder();

        AssistantChatMessage? lastMessage = null;
        ChatMessageNode? lastNode = null;

        for (var i = lastUserIndex + 1; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (node.MessageKind != ChatMessageKind.Assistant) continue;
            if (!node.IsMessageLoaded) continue;
            if (node.Message is not AssistantChatMessage message) continue;

            assistantCount++;
            lastMessage = message;
            lastNode = node;

            var usage = message.UsageDetails;
            if (usage is { HasUsage: true })
            {
                hasUsage = true;
                input = SafeAdd(input, Math.Max(0, usage.InputTokenCount));
                cached = SafeAdd(cached, Math.Max(0, usage.CachedInputTokenCount));
                hasCached |= usage.HasCachedInputTokenCount;
                output = SafeAdd(output, Math.Max(0, usage.OutputTokenCount));
                reasoning = SafeAdd(reasoning, Math.Max(0, usage.ReasoningTokenCount));
                total = SafeAdd(total, Math.Max(0, usage.TotalTokenCount));
                generationSeconds += Math.Max(0, usage.TotalGenerationSeconds);
            }

            var spans = message.Spans;
            if (spans is null) continue;

            var spanLimit = Math.Min(spans.Count, MaxSpansPerMessage);
            for (var s = 0; s < spanLimit; s++)
            {
                var span = spans[s];
                spanCount++;
                switch (span)
                {
                    case AssistantChatMessageTextSpan textSpan:
                        var content = textSpan.Content;
                        if (!string.IsNullOrEmpty(content) && text.Length < MaxTextLength)
                        {
                            text.Append(content);
                        }
                        break;

                    case AssistantChatMessageReasoningSpan:
                        reasoningSpanCount++;
                        break;

                    case AssistantChatMessageFunctionCallSpan functionCallSpan:
                        var functionCalls = functionCallSpan.FunctionCalls;
                        if (functionCalls is null) break;
                        for (var f = 0; f < functionCalls.Count; f++)
                        {
                            try
                            {
                                var records = functionCalls[f].Calls;
                                if (records.IsDefaultOrEmpty) continue;
                                foreach (var record in records)
                                {
                                    toolCallCount++;
                                    var name = !string.IsNullOrEmpty(record.FunctionName)
                                        ? record.FunctionName
                                        : record.PluginName;
                                    if (!string.IsNullOrWhiteSpace(name)) toolNames.Add(name);
                                }
                            }
                            catch
                            {
                                // A disposed or partially loaded tool call should not lose the round.
                            }
                        }
                        break;
                }
            }
        }

        if (assistantCount == 0 || lastMessage is null || lastNode is null) return null;
        if (!hasUsage && text.Length == 0 && toolCallCount == 0 && spanCount == 0 &&
            !lastMessage.IsCanceled && lastMessage.Error is null)
        {
            return null;
        }

        var finishedAt = lastMessage.FinishedAt != default ? lastMessage.FinishedAt : DateTimeOffset.UtcNow;
        var textValue = text.ToString();

        return new RoundMetrics
        {
            ChatId = data.Metadata.Id,
            AssistantNodeId = lastNode.Id,
            StartedAt = nodes[lastUserIndex].CreatedAt,
            FinishedAt = finishedAt,
            InputTokens = input,
            CachedInputTokens = cached,
            OutputTokens = output,
            ReasoningTokens = reasoning,
            TotalTokens = total > 0 ? total : SafeAdd(input, output),
            HasUsage = hasUsage,
            HasCachedInputCount = hasCached,
            GenerationSeconds = generationSeconds,
            AssistantMessageCount = assistantCount,
            SpanCount = spanCount,
            ReasoningSpanCount = reasoningSpanCount,
            ToolCallCount = toolCallCount,
            DistinctToolCount = toolNames.Count,
            CodeBlockCount = CountCodeBlocks(textValue),
            TextLength = textValue.Length,
            IsCanceled = lastMessage.IsCanceled,
            HasError = lastMessage.Error is not null
        };
    }

    private static long SafeAdd(long left, long right) =>
        left > long.MaxValue - right ? long.MaxValue : left + right;

    private static int CountCodeBlocks(string text)
    {
        var fences = 0;
        var index = 0;
        while (index < text.Length)
        {
            var found = text.IndexOf("```", index, StringComparison.Ordinal);
            if (found < 0) break;
            fences++;
            index = found + 3;
        }

        return Math.Min(20, fences / 2);
    }
}