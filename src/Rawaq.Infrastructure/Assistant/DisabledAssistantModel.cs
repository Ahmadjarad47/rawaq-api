using Rawaq.Application.Abstractions.Assistant;

namespace Rawaq.Infrastructure.Assistant;

/// <summary>R1: the model when no API key is configured. Questions are refused before they reach it; calling it anyway is a bug.</summary>
public sealed class DisabledAssistantModel : IAssistantModel
{
    public bool IsEnabled => false;

    public string? ModelName => null;

    public IAsyncEnumerable<ModelEvent> StreamAsync(ModelRequest request, CancellationToken cancellationToken) =>
        throw new AssistantModelException("The assistant is disabled: no Anthropic API key is configured.");
}
