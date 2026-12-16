namespace Rawaq.Application.Abstractions.Assistant;

/// <summary>The limits of the assistant (configuration section <c>Assistant</c>, spec 11 section 6); registered as a singleton by Infrastructure.</summary>
public sealed record AssistantSettings
{
    public const string Section = "Assistant";

    /// <summary>R8.</summary>
    public int MaxToolRounds { get; init; } = 8;

    /// <summary>R5.</summary>
    public int MaxQuestionsPerConversation { get; init; } = 40;

    /// <summary>R7.</summary>
    public int DailyQuestionsPerUser { get; init; } = 150;

    /// <summary>R4: a lock older than this is considered abandoned (the server died mid answer). Never shorter than <see cref="StaleLock"/> allows.</summary>
    public int StaleLockMinutes { get; init; } = 5;

    /// <summary>
    /// The longest one answer may run (all model rounds and tool calls); the runner stops it there and stores it as failed. A model round alone may
    /// take up to its own timeout (120 s), so this is a hard ceiling, not the usual length.
    /// </summary>
    public int MaxTurnMinutes { get; init; } = 10;

    /// <summary>
    /// R4 as applied: a lock counts as abandoned only after the longest possible answer (plus one minute), so a still-running answer never loses its
    /// lock, its conversation or its audit row to a second question or a delete.
    /// </summary>
    public TimeSpan StaleLock => TimeSpan.FromMinutes(Math.Max(StaleLockMinutes, MaxTurnMinutes + 1));

    public TimeSpan MaxTurn => TimeSpan.FromMinutes(MaxTurnMinutes);

    /// <summary>R10: a tool result longer than this is cut.</summary>
    public int MaxToolResultChars { get; init; } = 12_000;
}
