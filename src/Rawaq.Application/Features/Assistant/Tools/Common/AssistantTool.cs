using System.Text.Json;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Tools.Common;

/// <summary>Base of the tools: the definition as properties and a helper that sends a query with the call's own sender.</summary>
public abstract class AssistantTool : IAssistantTool
{
    public abstract string Name { get; }

    public abstract string Description { get; }

    public abstract string Label { get; }

    public abstract IReadOnlyList<string> Permissions { get; }

    public abstract JsonElement InputSchema { get; }

    public abstract Task<ToolOutcome> ExecuteAsync(JsonElement input, AssistantToolContext context, CancellationToken cancellationToken);

    protected static async Task<Result<T>> AskAsync<T>(AssistantToolContext context, Mediator.IQuery<Result<T>> query, CancellationToken cancellationToken) =>
        await context.Sender.Send(query, cancellationToken);
}
