using Rawaq.Domain.Common;

namespace Rawaq.Domain.Assistant;

/// <summary>
/// A chat of one user with the management assistant (<c>assistant.conversations</c>, spec 11). Only its owner sees it (R2). One question at a time (R4:
/// <see cref="InFlightSince"/> is the lock, a stale lock frees itself) and at most a fixed number of questions (R5). The messages are their own rows.
/// </summary>
public sealed class Conversation : Entity
{
    public const int TitleMaxLength = 120;
    public const int AutoTitleLength = 60;

    private Conversation()
    {
    }

    public Guid UserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public int QuestionCount { get; private set; }

    /// <summary>R4: set while a question is being answered; null when idle.</summary>
    public DateTimeOffset? InFlightSince { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset LastMessageAt { get; private set; }

    public static Result<Conversation> Create(Guid userId, string? title, DateTimeOffset now)
    {
        var clean = title?.Trim() ?? string.Empty;
        if (clean.Length > TitleMaxLength)
        {
            return AssistantErrors.TitleInvalid;
        }

        return new Conversation { UserId = userId, Title = clean, CreatedAt = now, UpdatedAt = now, LastMessageAt = now };
    }

    public Result Rename(string? title, DateTimeOffset now)
    {
        var clean = title?.Trim() ?? string.Empty;
        if (clean.Length is 0 or > TitleMaxLength)
        {
            return AssistantErrors.TitleInvalid;
        }

        Title = clean;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// R4, R5: takes the lock for a new question and counts it. An untitled chat takes the start of its first question as its title.
    /// Returns the number of the question (1 based), which numbers its two messages.
    /// </summary>
    public Result<int> Begin(string question, DateTimeOffset now, int maxQuestions, TimeSpan staleAfter)
    {
        if (InFlightSince is { } since && now - since < staleAfter)
        {
            return AssistantErrors.Busy;
        }

        if (QuestionCount >= maxQuestions)
        {
            return AssistantErrors.ConversationFull;
        }

        if (Title.Length == 0)
        {
            var text = question.Trim().ReplaceLineEndings(" ");
            Title = text.Length > AutoTitleLength ? text[..AutoTitleLength].TrimEnd() + "…" : text;
        }

        QuestionCount++;
        InFlightSince = now;
        LastMessageAt = now;
        UpdatedAt = now;
        return QuestionCount;
    }

    /// <summary>R4, R13: releases the lock once the answer is stored (complete, failed or interrupted).</summary>
    public void Finish(DateTimeOffset now)
    {
        InFlightSince = null;
        LastMessageAt = now;
        UpdatedAt = now;
    }

    /// <summary>The sequence number of the user message of question <paramref name="number"/>; the answer is the next one.</summary>
    public static int UserSeq(int number) => (2 * number) - 1;
}
