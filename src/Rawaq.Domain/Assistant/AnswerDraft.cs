namespace Rawaq.Domain.Assistant;

/// <summary>What an answer carries when it is stored (spec 11, <c>assistant.messages</c>).</summary>
public sealed record AnswerDraft(
    string Text,
    string Blocks,
    string Tools,
    MessageStatus Status,
    string? StopReason,
    string? Model,
    int InputTokens,
    int OutputTokens,
    int CacheReadTokens,
    int CacheWriteTokens,
    string? ErrorCode);
