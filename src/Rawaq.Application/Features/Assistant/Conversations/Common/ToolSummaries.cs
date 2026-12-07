using System.Text.Json;

namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>The JSON of <c>messages.tools</c>.</summary>
public static class ToolSummaries
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Serialize(IReadOnlyList<ToolUseSummary> tools) => JsonSerializer.Serialize(tools, Json);

    public static IReadOnlyList<ToolUseSummary> Parse(string json) => JsonSerializer.Deserialize<List<ToolUseSummary>>(json, Json) ?? [];
}
