using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>The JSON of tool results: camelCase, compact, nulls left out, dates as <c>yyyy-MM-dd</c>.</summary>
public static class ToolJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Serialize(object value) => JsonSerializer.Serialize(value, value.GetType(), Options);

    /// <summary>The schema of a tool input, from an anonymous object.</summary>
    public static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema, schema.GetType(), Options);
}
