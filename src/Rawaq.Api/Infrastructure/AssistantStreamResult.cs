using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Rawaq.Application.Features.Assistant.Questions.Common;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// Spec 11 section 7: the body of <c>POST /assistant/conversations/{id}/messages</c>. Each event is written and flushed as it comes
/// (<c>event: name</c> + <c>data: json</c>), with a <c>: ping</c> comment every 15 seconds while the model thinks or a tool runs. When the client leaves, writing stops;
/// the runner still stores the answer (R13).
/// </summary>
public sealed class AssistantStreamResult(IAsyncEnumerable<StreamEvent> events) : IResult
{
    private static readonly TimeSpan PingEvery = TimeSpan.FromSeconds(15);

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        var response = httpContext.Response;
        response.ContentType = "text/event-stream; charset=utf-8";
        response.Headers.CacheControl = "no-cache, no-transform";
        response.Headers["X-Accel-Buffering"] = "no";
        httpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        var json = httpContext.RequestServices.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions;
        var aborted = httpContext.RequestAborted;
        var writer = response.BodyWriter;
        var gate = new SemaphoreSlim(1, 1);
        using var stopPing = CancellationTokenSource.CreateLinkedTokenSource(aborted);
        var ping = PingAsync(writer, gate, stopPing.Token);

        try
        {
            await WriteAsync(writer, gate, "retry: 3000\n\n", aborted);
            await foreach (var item in events)
            {
                var data = JsonSerializer.Serialize(item, item.GetType(), json);
                await WriteAsync(writer, gate, $"event: {item.EventName()}\ndata: {data}\n\n", aborted);
            }
        }
        catch (OperationCanceledException) when (aborted.IsCancellationRequested)
        {
            // the client left; the runner has stored what it had
        }
        finally
        {
            await stopPing.CancelAsync();
            await ping;
            gate.Dispose();
        }
    }

    private static async Task PingAsync(PipeWriter writer, SemaphoreSlim gate, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(PingEvery, cancellationToken);
                await WriteAsync(writer, gate, ": ping\n\n", cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // stream finished
        }
    }

    private static async Task WriteAsync(PipeWriter writer, SemaphoreSlim gate, string text, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            await writer.WriteAsync(Encoding.UTF8.GetBytes(text), cancellationToken);
            await writer.FlushAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }
}
