using Rawaq.Domain.Common;

namespace Rawaq.Domain.Assistant;

/// <summary>
/// One message of a conversation (<c>assistant.messages</c>, spec 11), append only. <see cref="Blocks"/> keeps the exact content sent to or received from the model
/// (thinking, tool calls and results included) so the history is replayed byte for byte; <see cref="Text"/> is what people read; <see cref="Tools"/> a short summary
/// of the tools an answer used.
/// </summary>
public sealed class ConversationMessage : Entity
{
    public const int QuestionMaxLength = 2000;

    private ConversationMessage(Guid id)
        : base(id)
    {
    }

    private ConversationMessage()
    {
    }

    public Guid ConversationId { get; private set; }

    public int Seq { get; private set; }

    public MessageRole Role { get; private set; }

    public string Text { get; private set; } = string.Empty;

    /// <summary>JSON array of the model turns of this message.</summary>
    public string Blocks { get; private set; } = "[]";

    /// <summary>JSON array of <c>{name, ok, denied, ms}</c>.</summary>
    public string Tools { get; private set; } = "[]";

    public MessageStatus Status { get; private set; }

    public string? StopReason { get; private set; }

    public string? Model { get; private set; }

    public int InputTokens { get; private set; }

    public int OutputTokens { get; private set; }

    public int CacheReadTokens { get; private set; }

    public int CacheWriteTokens { get; private set; }

    public string? ErrorCode { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static ConversationMessage Question(Guid conversationId, int number, string text, string blocks, DateTimeOffset now) => new()
    {
        ConversationId = conversationId,
        Seq = Conversation.UserSeq(number),
        Role = MessageRole.User,
        Text = text,
        Blocks = blocks,
        Status = MessageStatus.Complete,
        CreatedAt = now,
    };

    /// <summary>The answer of question <paramref name="number"/>; its id was announced to the client when the question started.</summary>
    public static ConversationMessage Answer(Guid id, Guid conversationId, int number, AnswerDraft draft, DateTimeOffset now) => new(id)
    {
        ConversationId = conversationId,
        Seq = Conversation.UserSeq(number) + 1,
        Role = MessageRole.Assistant,
        Text = draft.Text,
        Blocks = draft.Blocks,
        Tools = draft.Tools,
        Status = draft.Status,
        StopReason = draft.StopReason,
        Model = draft.Model,
        InputTokens = draft.InputTokens,
        OutputTokens = draft.OutputTokens,
        CacheReadTokens = draft.CacheReadTokens,
        CacheWriteTokens = draft.CacheWriteTokens,
        ErrorCode = draft.ErrorCode,
        CreatedAt = now,
    };
}
