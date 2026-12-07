using System.Text.Json;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>
/// One read-only tool of the assistant (spec 11 section 5). It wraps existing queries through <c>ISender</c>, runs with the asking user's permissions
/// (every key in <see cref="Permissions"/>; the model is only offered the tools the user holds) and returns compact JSON without free text (R10).
/// </summary>
public interface IAssistantTool
{
    /// <summary>snake_case name the model calls.</summary>
    string Name { get; }

    /// <summary>English description for the model: what it returns and when to use it.</summary>
    string Description { get; }

    /// <summary>Arabic label of the stream <c>tool</c> event («عم إقرأ المبيعات…»).</summary>
    string Label { get; }

    /// <summary>Every key the user must hold.</summary>
    IReadOnlyList<string> Permissions { get; }

    /// <summary>Strict JSON schema of the input (every property required, <c>additionalProperties: false</c>).</summary>
    JsonElement InputSchema { get; }

    Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken);
}
