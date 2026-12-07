using System.Text.Json;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>
/// Builds strict tool schemas (spec 11 section 5): an object whose properties are all required, no extra properties; an optional value is a union with
/// <c>null</c>. Only keywords strict mode accepts are used; ranges and formats are in the descriptions and checked by the tool (R9).
/// </summary>
public static class ToolSchema
{
    public static readonly JsonElement Empty = Shape();

    public static JsonElement Shape(params (string Name, object Schema)[] properties) => ToolJson.Schema(new Dictionary<string, object>
    {
        ["type"] = "object",
        ["properties"] = properties.ToDictionary(p => p.Name, p => p.Schema),
        ["required"] = properties.Select(p => p.Name).ToArray(),
        ["additionalProperties"] = false,
    });

    public static object Date(string description) => new { type = "string", description = description + " Format YYYY-MM-DD." };

    public static object NullableDate(string description) => new { type = new[] { "string", "null" }, description = description + " Format YYYY-MM-DD, or null." };

    public static object Text(string description) => new { type = "string", description };

    public static object NullableText(string description) => new { type = new[] { "string", "null" }, description = description + " Or null." };

    public static object NullableInteger(string description) => new { type = new[] { "integer", "null" }, description = description + " Or null for the default." };

    public static object Choice(string description, params string[] values) => new { type = "string", @enum = values, description };

    public static object NullableChoice(string description, params string[] values) => new Dictionary<string, object>
    {
        ["anyOf"] = new object[] { new { type = "string", @enum = values }, new { type = "null" } },
        ["description"] = description + " Or null for any.",
    };
}
