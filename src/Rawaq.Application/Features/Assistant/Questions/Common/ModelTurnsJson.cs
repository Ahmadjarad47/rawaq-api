using System.Text.Json;
using Rawaq.Application.Abstractions.Assistant;

namespace Rawaq.Application.Features.Assistant.Questions.Common;

/// <summary>The JSON of <c>messages.blocks</c>: the model turns of a message, kept exactly (thinking signatures, tool inputs) for the replay.</summary>
public static class ModelTurnsJson
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(IReadOnlyList<ModelMessage> turns) => JsonSerializer.Serialize(turns, Json);

    public static IReadOnlyList<ModelMessage> Parse(string json) => JsonSerializer.Deserialize<List<ModelMessage>>(json, Json) ?? [];
}
