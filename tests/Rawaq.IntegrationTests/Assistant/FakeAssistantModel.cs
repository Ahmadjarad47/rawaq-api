using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Rawaq.Application.Abstractions.Assistant;

namespace Rawaq.IntegrationTests.Assistant;

/// <summary>
/// A scripted stand-in for Claude (no API key, no network): each call takes the next step of the script (a text answer by default), and every request is
/// recorded so the tests can check what the model was offered and what history it got.
/// </summary>
public sealed class FakeAssistantModel : IAssistantModel
{
    public delegate IAsyncEnumerable<ModelEvent> Step(ModelRequest request, CancellationToken cancellationToken);

    private readonly ConcurrentQueue<Step> _script = new();
    private int _calls;

    public bool IsEnabled => true;

    public string? ModelName => "fake-model";

    public ConcurrentQueue<ModelRequest> Requests { get; } = new();

    public IReadOnlyList<ModelRequest> RequestList => [.. Requests];

    public void Enqueue(Step step) => _script.Enqueue(step);

    /// <summary>An answer in text (sent as two deltas), with a thinking block like the real model.</summary>
    public void Reply(string text) => Enqueue((_, _) => Turn([new ModelTextDelta(text[..(text.Length / 2)]), new ModelTextDelta(text[(text.Length / 2)..])], text, null));

    /// <summary>A turn that calls tools (name, input object) after a short sentence.</summary>
    public void CallTools(params (string Name, object Input)[] calls) =>
        Enqueue((_, _) => Turn([new ModelTextDelta("خليني شوف.")], "خليني شوف.", calls));

    /// <summary>Like <see cref="CallTools"/>, but runs <paramref name="action"/> first, while the answer is in flight (a change made mid turn).</summary>
    public void CallToolsAfter(Func<Task> action, params (string Name, object Input)[] calls) =>
        Enqueue((_, _) => AfterAsync(action, Turn([new ModelTextDelta("خليني شوف.")], "خليني شوف.", calls)));

    /// <summary>Like <see cref="Reply"/>, but runs <paramref name="action"/> first, while the answer is in flight.</summary>
    public void ReplyAfter(Func<Task> action, string text) => Enqueue((_, _) => AfterAsync(action, Turn([new ModelTextDelta(text)], text, null)));

    /// <summary>The model service fails after the first piece of text (R11).</summary>
    public void FailAfterText() => Enqueue(FailingAsync);

    public void Clear()
    {
        _script.Clear();
        Requests.Clear();
    }

    public IAsyncEnumerable<ModelEvent> StreamAsync(ModelRequest request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        return _script.TryDequeue(out var step) ? step(request, cancellationToken) : Turn([new ModelTextDelta("تم.")], "تم.", null);
    }

    private async IAsyncEnumerable<ModelEvent> Turn(ModelEvent[] deltas, string text, (string Name, object Input)[]? calls)
    {
        var n = Interlocked.Increment(ref _calls);
        foreach (var delta in deltas)
        {
            await Task.Yield();
            yield return delta;
        }

        List<ModelBlock> content = [new ThinkingBlock(string.Empty, $"sig-{n}"), new TextBlock(text)];
        if (calls is not null)
        {
            content.AddRange(calls.Select((c, i) => (ModelBlock)new ToolUseBlock($"toolu_{n}_{i}", c.Name, JsonSerializer.SerializeToElement(c.Input))));
        }

        yield return new ModelTurnCompleted(
            new ModelMessage(ModelMessage.Assistant, content),
            calls is null ? "end_turn" : "tool_use",
            new ModelUsage(100, 20, 60, 10),
            "fake-model");
    }

    private static async IAsyncEnumerable<ModelEvent> AfterAsync(Func<Task> action, IAsyncEnumerable<ModelEvent> turn)
    {
        await action();
        await foreach (var item in turn)
        {
            yield return item;
        }
    }

    private static async IAsyncEnumerable<ModelEvent> FailingAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        yield return new ModelTextDelta("بلّشت");
        throw new AssistantModelException("upstream 529 overloaded");
    }
}
