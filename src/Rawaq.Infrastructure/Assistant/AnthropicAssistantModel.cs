using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using Rawaq.Application.Abstractions.Assistant;

namespace Rawaq.Infrastructure.Assistant;

/// <summary>
/// Claude through the official Anthropic SDK (spec 11 section 6): Opus 5.5 with adaptive thinking, strict tools, streaming, the system prompt and the tool list cached
/// (one breakpoint on the system prompt, automatic caching of the conversation), server-side fallbacks. The SDK types never leave this class: it maps
/// <see cref="ModelRequest"/> to a request and the stream back to <see cref="ModelEvent"/>s. Every SDK failure becomes <see cref="AssistantModelException"/>.
/// </summary>
public sealed class AnthropicAssistantModel(IAnthropicClient client, AnthropicOptions options) : IAssistantModel
{
    public const string FallbackBeta = "server-side-fallback-2026-07-01";

    public bool IsEnabled => true;

    public string? ModelName => options.Model;

    public async IAsyncEnumerable<ModelEvent> StreamAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var parameters = BuildParams(request);
        var blocks = new SortedDictionary<long, BlockBuilder>();
        var stopReason = "end_turn";
        var model = options.Model;
        long input = 0, output = 0, cacheRead = 0, cacheWrite = 0;

        IAsyncEnumerator<BetaRawMessageStreamEvent> stream;
        try
        {
            stream = client.Beta.Messages.CreateStreaming(parameters, cancellationToken).GetAsyncEnumerator(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new AssistantModelException("The Anthropic request could not start.", ex);
        }

        try
        {
            while (true)
            {
                bool hasNext;
                try
                {
                    hasNext = await stream.MoveNextAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new AssistantModelException("The Anthropic stream failed.", ex);
                }

                if (!hasNext)
                {
                    break;
                }

                var item = stream.Current;
                if (item.TryPickStart(out var start))
                {
                    model = start.Message.Model;
                    input = start.Message.Usage.InputTokens;
                    cacheRead = start.Message.Usage.CacheReadInputTokens ?? 0;
                    cacheWrite = start.Message.Usage.CacheCreationInputTokens ?? 0;
                    output = start.Message.Usage.OutputTokens;
                }
                else if (item.TryPickContentBlockStart(out var blockStart))
                {
                    blocks[blockStart.Index] = BlockBuilder.Start(blockStart.ContentBlock);
                }
                else if (item.TryPickContentBlockDelta(out var blockDelta) && blocks.TryGetValue(blockDelta.Index, out var builder))
                {
                    var text = builder.Apply(blockDelta.Delta);
                    if (text is { Length: > 0 })
                    {
                        yield return new ModelTextDelta(text);
                    }
                }
                else if (item.TryPickDelta(out var messageDelta))
                {
                    if (messageDelta.Delta.StopReason is { } reason)
                    {
                        stopReason = reason.Raw();
                    }

                    output = messageDelta.Usage.OutputTokens;
                    input = messageDelta.Usage.InputTokens ?? input;
                    cacheRead = messageDelta.Usage.CacheReadInputTokens ?? cacheRead;
                    cacheWrite = messageDelta.Usage.CacheCreationInputTokens ?? cacheWrite;
                }
            }
        }
        finally
        {
            await stream.DisposeAsync();
        }

        var content = blocks.Values.Select(b => b.Build()).OfType<ModelBlock>().ToList();
        yield return new ModelTurnCompleted(
            new ModelMessage(ModelMessage.Assistant, content),
            stopReason,
            new ModelUsage((int)input, (int)output, (int)cacheRead, (int)cacheWrite),
            model);
    }

    /// <summary>The request, public for the tests (no network needed to check its shape).</summary>
    public MessageCreateParams BuildParams(ModelRequest request)
    {
        var hasTools = request.Tools.Count > 0;
        return new MessageCreateParams
        {
            Model = options.Model,
            MaxTokens = options.MaxTokens,
            Thinking = new BetaThinkingConfigAdaptive(),
            OutputConfig = new BetaOutputConfig { Effort = ParseEffort(options.Effort) },

            // The stable prefix: tools (in a fixed order) then this system prompt, cached up to here.
            System = new List<BetaTextBlockParam> { new() { Text = request.System, CacheControl = new BetaCacheControlEphemeral() } },
            Tools = hasTools ? [.. request.Tools.Select(ToTool)] : null,
            ToolChoice = !hasTools ? null : request.AllowTools ? new BetaToolChoiceAuto() : new BetaToolChoiceNone(),
            Messages = [.. request.Messages.Select(ToParam)],

            // Automatic caching of the conversation so far (the rounds of one answer and the next question reuse it).
            CacheControl = new BetaCacheControlEphemeral(),
            Betas = options.Fallbacks ? [FallbackBeta] : null,
            Fallbacks = options.Fallbacks ? new BetaFallbacksParam(new Default()) : null,
        };
    }

    private static BetaToolUnion ToTool(ModelToolDefinition tool) => new BetaTool
    {
        Name = tool.Name,
        Description = tool.Description,
        InputSchema = InputSchema.FromRawUnchecked(ToDictionary(tool.InputSchema)),
        Strict = true,
    };

    private static BetaMessageParam ToParam(ModelMessage message)
    {
        List<BetaContentBlockParam> content = [.. message.Content.Select(ToParam)];
        return message.Role == ModelMessage.Assistant
            ? new BetaAssistantMessageParam { Content = content }
            : new BetaUserMessageParam { Content = content };
    }

    private static BetaContentBlockParam ToParam(ModelBlock block) => block switch
    {
        TextBlock t => new BetaTextBlockParam { Text = t.Text },
        ThinkingBlock t => new BetaThinkingBlockParam { Thinking = t.Thinking, Signature = t.Signature },
        RedactedThinkingBlock r => new BetaRedactedThinkingBlockParam { Data = r.Data },
        ToolUseBlock u => new BetaToolUseBlockParam { ID = u.Id, Name = u.Name, Input = ToDictionary(u.Input) },
        ToolResultBlock r => new BetaToolResultBlockParam { ToolUseID = r.ToolUseId, Content = r.Content, IsError = r.IsError },
        FallbackBlock f => BetaFallbackBlockParam.FromRawUnchecked(ToDictionary(f.Raw)),
        _ => throw new InvalidOperationException("Unknown block " + block.GetType().Name),
    };

    private static Dictionary<string, JsonElement> ToDictionary(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
            ? element.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal)
            : [];

    private static Effort ParseEffort(string? effort) => effort?.ToLowerInvariant() switch
    {
        "low" => Effort.Low,
        "high" => Effort.High,

        "max" => Effort.Max,
        _ => Effort.Medium,
    };

    /// <summary>Accumulates one content block from its start event and its deltas.</summary>
    private sealed class BlockBuilder
    {
        private readonly StringBuilder _text = new();
        private readonly StringBuilder _json = new();
        private string _kind = "unknown";
        private string _signature = string.Empty;
        private string _id = string.Empty;
        private string _name = string.Empty;
        private string _data = string.Empty;
        private JsonElement _raw;

        public static BlockBuilder Start(ContentBlock block)
        {
            var builder = new BlockBuilder();
            if (block.TryPickBetaText(out var text))
            {
                builder._kind = "text";
                builder._text.Append(text.Text);
            }
            else if (block.TryPickBetaThinking(out var thinking))
            {
                builder._kind = "thinking";
                builder._text.Append(thinking.Thinking);
                builder._signature = thinking.Signature;
            }
            else if (block.TryPickBetaRedactedThinking(out var redacted))
            {
                builder._kind = "redacted_thinking";
                builder._data = redacted.Data;
            }
            else if (block.TryPickBetaToolUse(out var toolUse))
            {
                builder._kind = "tool_use";
                builder._id = toolUse.ID;
                builder._name = toolUse.Name;
            }
            else if (block.TryPickBetaFallback(out var fallback))
            {
                builder._kind = "fallback";
                builder._raw = JsonSerializer.SerializeToElement(fallback);
            }

            return builder;
        }

        /// <summary>Applies a delta; returns the visible text it added, if any.</summary>
        public string? Apply(BetaRawContentBlockDelta delta)
        {
            if (delta.TryPickText(out var text))
            {
                _text.Append(text.Text);
                return _kind == "text" ? text.Text : null;
            }

            if (delta.TryPickThinking(out var thinking))
            {
                _text.Append(thinking.Thinking);
            }
            else if (delta.TryPickSignature(out var signature))
            {
                _signature = signature.Signature;
            }
            else if (delta.TryPickInputJson(out var json))
            {
                _json.Append(json.PartialJson);
            }

            return null;
        }

        public ModelBlock? Build() => _kind switch
        {
            "text" => new TextBlock(_text.ToString()),
            "thinking" => new ThinkingBlock(_text.ToString(), _signature),
            "redacted_thinking" => new RedactedThinkingBlock(_data),
            "tool_use" => new ToolUseBlock(_id, _name, ParseInput(_json.ToString())),
            "fallback" => new FallbackBlock(_raw),
            _ => null,
        };

        /// <summary>Strict tools guarantee valid JSON; an empty input (a tool without parameters) is <c>{}</c>.</summary>
        private static JsonElement ParseInput(string json)
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return document.RootElement.Clone();
        }
    }
}
