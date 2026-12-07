using System.Net.Http.Json;
using System.Text.Json;

namespace Rawaq.IntegrationTests.Infrastructure;

/// <summary>One SSE message: <c>event</c>, <c>id</c>, <c>retry</c> and <c>data</c> lines up to the blank line.</summary>
public sealed record SseMessage(string? Event, string? Id, string? Retry, string Data)
{
    public JsonElement Json => JsonDocument.Parse(Data).RootElement;
}

/// <summary>A small EventSource: opens <c>/api/v1/events/stream</c> and reads messages with a timeout.</summary>
public sealed class SseClient : IAsyncDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly StreamReader _reader;

    private SseClient(HttpResponseMessage response, StreamReader reader)
    {
        Response = response;
        _reader = reader;
    }

    public HttpResponseMessage Response { get; }

    public static async Task<string> TicketAsync(HttpClient client, string? scope = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/events/ticket", new { scope });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("ticket").GetString()!;
    }

    /// <summary>Gets a ticket as the client's user and opens the stream (optionally resuming with the Last-Event-ID header).</summary>
    public static async Task<SseClient> ConnectAsync(HttpClient client, string? lastEventId = null, bool useQuery = false)
    {
        var ticket = await TicketAsync(client);
        var url = $"/api/v1/events/stream?ticket={Uri.EscapeDataString(ticket)}"
            + (useQuery && lastEventId is not null ? $"&lastEventId={Uri.EscapeDataString(lastEventId)}" : string.Empty);
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Accept", "text/event-stream");
        request.Headers.Add("Accept-Encoding", "br, gzip");
        if (!useQuery && lastEventId is not null)
        {
            request.Headers.Add("Last-Event-ID", lastEventId);
        }

        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        return new SseClient(response, new StreamReader(await response.Content.ReadAsStreamAsync()));
    }

    /// <summary>Gets a ticket of the given scope as the client's user and opens a stream at <paramref name="path"/> (for example the analytics stream).</summary>
    public static async Task<SseClient> ConnectToAsync(HttpClient client, string path, string scope)
    {
        var ticket = await TicketAsync(client, scope);
        var request = new HttpRequestMessage(HttpMethod.Get, $"{path}?ticket={Uri.EscapeDataString(ticket)}");
        request.Headers.Add("Accept", "text/event-stream");
        var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        return new SseClient(response, new StreamReader(await response.Content.ReadAsStreamAsync()));
    }

    public async Task<SseMessage> NextAsync(TimeSpan? timeout = null)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(10));
        string? type = null, id = null, retry = null;
        var data = new List<string>();
        try
        {
            while (true)
            {
                var line = await _reader.ReadLineAsync(cts.Token) ?? throw new EndOfStreamException("The stream closed.");
                if (line.Length == 0)
                {
                    if (type is not null || data.Count > 0 || id is not null || retry is not null)
                    {
                        return new SseMessage(type, id, retry, string.Join('\n', data));
                    }

                    continue;
                }

                var colon = line.IndexOf(':', StringComparison.Ordinal);
                if (colon == 0)
                {
                    continue;
                }

                var field = colon < 0 ? line : line[..colon];
                var value = colon < 0 ? string.Empty : line[(colon + 1)..].TrimStart(' ');
                switch (field)
                {
                    case "event": type = value; break;
                    case "id": id = value; break;
                    case "retry": retry = value; break;
                    case "data": data.Add(value); break;
                }
            }
        }
        catch (OperationCanceledException) when (!_cts.IsCancellationRequested)
        {
            throw new TimeoutException("No SSE message arrived in time.");
        }
    }

    /// <summary>The next message of the given type; other types (such as ping) are skipped.</summary>
    public async Task<SseMessage> NextOfTypeAsync(string type, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (true)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                throw new TimeoutException($"No '{type}' message arrived in time.");
            }

            var message = await NextAsync(remaining);
            if (message.Event == type)
            {
                return message;
            }
        }
    }

    public async Task<List<SseMessage>> ReadChangesAsync(int count, TimeSpan? timeout = null)
    {
        var list = new List<SseMessage>();
        while (list.Count < count)
        {
            list.Add(await NextOfTypeAsync("change", timeout));
        }

        return list;
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _reader.Dispose();
        Response.Dispose();
        _cts.Dispose();
    }
}
