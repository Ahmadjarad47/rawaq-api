using System.Net;
using System.Text;
using System.Text.Json;
using Anthropic;
using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Features.Assistant.Questions.Common;
using Rawaq.Infrastructure.Assistant;

namespace Rawaq.IntegrationTests.Assistant;

/// <summary>
/// S11.20: the Claude adapter with the real SDK and a fake HTTP handler (no key, no network): the request it sends (model, adaptive thinking, effort, strict tools
/// in order, cached system prompt, fallbacks) and how it reads a stream with thinking, text and a tool call.
/// </summary>
public sealed class AnthropicAssistantModelTests
{
    private const string Stream = """
        event: message_start
        data: {"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-5","content":[],"stop_reason":null,"stop_sequence":null,"usage":{"input_tokens":1200,"output_tokens":1,"cache_read_input_tokens":3000,"cache_creation_input_tokens":40}}}

        event: content_block_start
        data: {"type":"content_block_start","index":0,"content_block":{"type":"thinking","thinking":"","signature":""}}

        event: content_block_delta
        data: {"type":"content_block_delta","index":0,"delta":{"type":"signature_delta","signature":"sig-abc"}}

        event: content_block_stop
        data: {"type":"content_block_stop","index":0}

        event: content_block_start
        data: {"type":"content_block_start","index":1,"content_block":{"type":"text","text":""}}

        event: content_block_delta
        data: {"type":"content_block_delta","index":1,"delta":{"type":"text_delta","text":"خليني "}}

        event: content_block_delta
        data: {"type":"content_block_delta","index":1,"delta":{"type":"text_delta","text":"شوف."}}

        event: content_block_stop
        data: {"type":"content_block_stop","index":1}

        event: content_block_start
        data: {"type":"content_block_start","index":2,"content_block":{"type":"tool_use","id":"toolu_1","name":"get_sales","input":{},"caller":{"type":"direct"}}}

        event: content_block_delta
        data: {"type":"content_block_delta","index":2,"delta":{"type":"input_json_delta","partial_json":"{\"from\":\"2026-11-01\","}}

        event: content_block_delta
        data: {"type":"content_block_delta","index":2,"delta":{"type":"input_json_delta","partial_json":"\"to\":\"2026-11-30\",\"group_by\":\"month\",\"limit\":null}"}}

        event: content_block_stop
        data: {"type":"content_block_stop","index":2}

        event: message_delta
        data: {"type":"message_delta","delta":{"stop_reason":"tool_use","stop_sequence":null},"usage":{"output_tokens":87}}

        event: message_stop
        data: {"type":"message_stop"}


        """;

    private sealed class FakeHandler(string body) : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        public HttpRequestMessage? Request { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body.Replace("\r\n", "\n", StringComparison.Ordinal), Encoding.UTF8, "text/event-stream"),
            };
        }
    }

    private static (AnthropicAssistantModel Model, FakeHandler Handler) Create(string body = Stream)
    {
        var handler = new FakeHandler(body);
        var client = new AnthropicClient { ApiKey = "test-key-not-real", HttpClient = new HttpClient(handler), MaxRetries = 0 };
        return (new AnthropicAssistantModel(client, new AnthropicOptions { ApiKey = "test-key-not-real" }), handler);
    }

    private static ModelRequest Request(bool allowTools = true) => new(
        AssistantPrompt.System,
        [
            new ModelToolDefinition("get_sales", "Sales of a period.", JsonDocument.Parse("""{"type":"object","properties":{"from":{"type":"string"}},"required":["from"],"additionalProperties":false}""").RootElement),
            new ModelToolDefinition("get_site_traffic", "Traffic.", JsonDocument.Parse("""{"type":"object","properties":{},"required":[],"additionalProperties":false}""").RootElement),
        ],
        [
            new ModelMessage(ModelMessage.User, [new TextBlock("[context] today: 2026-12-07\n\nكم المبيعات؟")]),
            new ModelMessage(ModelMessage.Assistant, [new ThinkingBlock(string.Empty, "sig-old"), new ToolUseBlock("toolu_0", "get_sales", JsonDocument.Parse("""{"from":"2026-11-01"}""").RootElement)]),
            new ModelMessage(ModelMessage.User, [new ToolResultBlock("toolu_0", """{"totals":{"sales":1}}""", false)]),
        ],
        allowTools);

    [Fact]
    public async Task S11_20_the_request_is_opus_with_adaptive_thinking_strict_tools_and_a_cached_system_prompt()
    {
        var (model, handler) = Create();

        await foreach (var _ in model.StreamAsync(Request(), CancellationToken.None))
        {
        }

        var body = JsonDocument.Parse(handler.RequestBody!).RootElement;
        Assert.Equal("claude-opus-5-5", body.GetProperty("model").GetString());
        Assert.True(body.GetProperty("stream").GetBoolean());
        Assert.Equal("adaptive", body.GetProperty("thinking").GetProperty("type").GetString());
        Assert.Equal("medium", body.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Equal("ephemeral", body.GetProperty("system")[0].GetProperty("cache_control").GetProperty("type").GetString());
        Assert.Equal("ephemeral", body.GetProperty("cache_control").GetProperty("type").GetString());
        Assert.Equal(["get_sales", "get_site_traffic"], body.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()));
        Assert.All(body.GetProperty("tools").EnumerateArray(), t => Assert.True(t.GetProperty("strict").GetBoolean()));
        Assert.False(body.GetProperty("tools")[0].GetProperty("input_schema").GetProperty("additionalProperties").GetBoolean());
        Assert.Equal("auto", body.GetProperty("tool_choice").GetProperty("type").GetString());
        Assert.Equal("default", body.GetProperty("fallbacks").GetString());
        Assert.Contains(AnthropicAssistantModel.FallbackBeta, handler.Request!.Headers.GetValues("anthropic-beta").Single(), StringComparison.Ordinal);

        // The history is replayed as stored: the old thinking signature and the tool call input.
        var messages = body.GetProperty("messages");
        Assert.Equal(3, messages.GetArrayLength());
        Assert.Equal("sig-old", messages[1].GetProperty("content")[0].GetProperty("signature").GetString());
        Assert.Equal("2026-11-01", messages[1].GetProperty("content")[1].GetProperty("input").GetProperty("from").GetString());
        Assert.Equal("toolu_0", messages[2].GetProperty("content")[0].GetProperty("tool_use_id").GetString());

        // The key travels only in the header.
        Assert.DoesNotContain("test-key-not-real", handler.RequestBody!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task S11_20_the_last_round_asks_for_an_answer_without_tools()
    {
        var (model, handler) = Create();

        await foreach (var _ in model.StreamAsync(Request(allowTools: false), CancellationToken.None))
        {
        }

        Assert.Equal("none", JsonDocument.Parse(handler.RequestBody!).RootElement.GetProperty("tool_choice").GetProperty("type").GetString());
    }

    [Fact]
    public async Task S11_20_the_stream_becomes_text_deltas_and_one_completed_turn()
    {
        var (model, _) = Create();
        var events = new List<ModelEvent>();

        await foreach (var item in model.StreamAsync(Request(), CancellationToken.None))
        {
            events.Add(item);
        }

        Assert.Equal(["خليني ", "شوف."], events.OfType<ModelTextDelta>().Select(d => d.Text));
        var done = Assert.IsType<ModelTurnCompleted>(events[^1]);
        Assert.Equal("tool_use", done.StopReason);
        Assert.Equal("claude-opus-5-5", done.Model);
        Assert.Equal(new ModelUsage(1200, 87, 3000, 40), done.Usage);
        Assert.Equal("sig-abc", Assert.IsType<ThinkingBlock>(done.Message.Content[0]).Signature);
        Assert.Equal("خليني شوف.", Assert.IsType<TextBlock>(done.Message.Content[1]).Text);
        var call = Assert.IsType<ToolUseBlock>(done.Message.Content[2]);
        Assert.Equal("toolu_1", call.Id);
        Assert.Equal("month", call.Input.GetProperty("group_by").GetString());
    }

    [Fact]
    public async Task S11_20_an_http_failure_becomes_an_assistant_model_exception()
    {
        var handler = new FailingHandler();
        var client = new AnthropicClient { ApiKey = "test-key-not-real", HttpClient = new HttpClient(handler), MaxRetries = 0 };
        var model = new AnthropicAssistantModel(client, new AnthropicOptions { ApiKey = "test-key-not-real" });

        await Assert.ThrowsAsync<AssistantModelException>(async () =>
        {
            await foreach (var _ in model.StreamAsync(Request(), CancellationToken.None))
            {
            }
        });
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)529)
            {
                Content = new StringContent("""{"type":"error","error":{"type":"overloaded_error","message":"Overloaded"}}""", Encoding.UTF8, "application/json"),
            });
    }
}
