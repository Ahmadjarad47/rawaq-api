using Microsoft.AspNetCore.Http.Features;
using System.Text;
using Rawaq.Infrastructure.Analytics;

namespace Rawaq.Api.Infrastructure;

/// <summary>
/// R15: the body of <c>GET /analytics/stream</c>, written straight to the response pipe so the contract can be met to the letter: <c>retry: 3000</c> first, then the
/// <c>snapshot</c>, then the <c>hit</c>, <c>pulse</c> and <c>: keep-alive</c> frames as they come, no <c>id:</c> lines, a flush after each frame. It ends when the client goes away
/// or the stream is closed (the oldest of a user's streams beyond the limit).
/// </summary>
public sealed class AnalyticsStreamResult(AnalyticsClient client, AnalyticsSnapshotService snapshots) : IResult
{
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        var response = httpContext.Response;
        response.ContentType = "text/event-stream; charset=utf-8";
        response.Headers.CacheControl = "no-cache, no-transform";
        response.Headers["X-Accel-Buffering"] = "no";
        if (httpContext.Request.Protocol is "HTTP/1.1" or "HTTP/1.0")
        {
            response.Headers.Connection = "keep-alive";
        }

        httpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        var cancellationToken = httpContext.RequestAborted;
        var writer = response.BodyWriter;
        try
        {
            await WriteAsync(writer, "retry: 3000\n\n", cancellationToken);
            var snapshot = await snapshots.GetAsync(cancellationToken);
            client.SnapshotCovers = snapshot.LastId;
            await WriteAsync(writer, "event: snapshot\ndata: " + snapshot.Json + "\n\n", cancellationToken);

            await foreach (var frame in client.Channel.Reader.ReadAllAsync(cancellationToken))
            {
                if (frame.StreamId is { } id && client.SnapshotCovers is { } covered && id <= covered)
                {
                    continue;
                }

                await WriteAsync(writer, frame.Text, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // the client left
        }
        finally
        {
            client.Dispose();
        }
    }

    private static async Task WriteAsync(System.IO.Pipelines.PipeWriter writer, string text, CancellationToken cancellationToken)
    {
        await writer.WriteAsync(Encoding.UTF8.GetBytes(text), cancellationToken);
        await writer.FlushAsync(cancellationToken);
    }
}
