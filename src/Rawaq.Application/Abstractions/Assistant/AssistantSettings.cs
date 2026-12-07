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

    /// <summary>R4: a lock older than this is considered abandoned (the server died mid answer).</summary>
    public int StaleLockMinutes { get; init; } = 5;

    /// <summary>R10: a tool result longer than this is cut.</summary>
    public int MaxToolResultChars { get; init; } = 12_000;
}
