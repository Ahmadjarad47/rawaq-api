namespace Rawaq.Application.Abstractions.Assistant;

/// <summary>
/// The language model behind the management assistant (spec 11 section 6). Infrastructure has the Claude implementation and a disabled one (no API key, R1);
/// tests script a fake. It never sees the database: it gets the tool definitions and the turns, and returns one model turn per call.
/// </summary>
public interface IAssistantModel
{
    /// <summary>R1: false when no API key is configured; questions are then refused before anything is written.</summary>
    bool IsEnabled { get; }

    /// <summary>The model id (for the status and the stored answers), null when disabled.</summary>
    string? ModelName { get; }

    /// <summary>
    /// Streams one model turn: zero or more <see cref="ModelTextDelta"/> then exactly one <see cref="ModelTurnCompleted"/>.
    /// Throws <see cref="AssistantModelException"/> when the service fails; cancellation stops the request.
    /// </summary>
    IAsyncEnumerable<ModelEvent> StreamAsync(ModelRequest request, CancellationToken cancellationToken);
}
