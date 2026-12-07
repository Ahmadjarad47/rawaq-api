using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Rawaq.Application.Abstractions.Assistant;
using Rawaq.IntegrationTests.Infrastructure;

namespace Rawaq.IntegrationTests.Assistant;

/// <summary>Helpers for part 11: a host with the fake model, users with chosen permissions, and the answer stream read back as events.</summary>
public static class AssistantApi
{
    public const string Base = "/api/v1/assistant";

    public sealed record SseEvent(string Name, JsonElement Data);

    /// <summary>A second API instance whose model is <paramref name="model"/> (the shared host has no key, so it is disabled).</summary>
    public static WebApplicationFactory<Program> HostWith(ApiFactory factory, FakeAssistantModel model, params (string Key, string Value)[] settings) =>
        factory.CreateHost(configure: b =>
        {
            foreach (var (key, value) in settings)
            {
                b.UseSetting(key, value);
            }

            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<IAssistantModel>();
                s.AddSingleton<IAssistantModel>(model);
            });
        });

    /// <summary>A fresh user holding <c>assistant.view</c> and <paramref name="permissions"/>.</summary>
    public static (Guid Id, HttpClient Client) User(ApiFactory factory, WebApplicationFactory<Program>? host, params string[] permissions)
    {
        var id = Guid.CreateVersion7();
        factory.Permissions.Grant(id, "assistant.view");
        foreach (var permission in permissions)
        {
            factory.Permissions.Grant(id, permission);
        }

        return (id, factory.ClientFor(id, host));
    }

    public static async Task<JsonElement> NewConversationAsync(HttpClient client, string? title = null)
    {
        var response = await client.PostAsJsonAsync($"{Base}/conversations", new { title });
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> PostQuestionAsync(HttpClient client, Guid conversationId, string text) =>
        client.PostAsJsonAsync($"{Base}/conversations/{conversationId}/messages", new { text });

    /// <summary>Asks and reads the whole stream (it ends with done or error).</summary>
    public static async Task<IReadOnlyList<SseEvent>> AskAsync(HttpClient client, Guid conversationId, string text)
    {
        var response = await PostQuestionAsync(client, conversationId, text);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        return Parse(await response.Content.ReadAsStringAsync());
    }

    public static IReadOnlyList<SseEvent> Parse(string body) =>
        [
            .. body.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
                .Select(frame => frame.Split('\n'))
                .Where(lines => lines.Any(l => l.StartsWith("event: ", StringComparison.Ordinal)))
                .Select(lines => new SseEvent(
                    lines.First(l => l.StartsWith("event: ", StringComparison.Ordinal))["event: ".Length..],
                    JsonDocument.Parse(lines.First(l => l.StartsWith("data: ", StringComparison.Ordinal))["data: ".Length..]).RootElement.Clone())),
        ];

    public static Guid IdOf(JsonElement element) => element.GetProperty("id").GetGuid();

    public static async Task<string> CodeOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    /// <summary>The tool results the model received in a request (the user turn after its tool calls).</summary>
    public static IReadOnlyList<ToolResultBlock> ToolResults(ModelRequest request) =>
        [.. request.Messages[^1].Content.OfType<ToolResultBlock>()];
}
