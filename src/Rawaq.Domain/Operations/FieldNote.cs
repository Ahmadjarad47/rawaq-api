using Rawaq.Domain.Common;

namespace Rawaq.Domain.Operations;

/// <summary>
/// A note a technician wrote on site about a job or a service visit (<c>operations.field_notes</c>, spec 17 R7): the text, who wrote it (with the name kept as it was) and when.
/// It belongs to exactly one of the two; it goes away with its job or visit (cascade). Never edited.
/// </summary>
public sealed class FieldNote : Entity
{
    public const int TextMaxLength = 500;
    public const int AuthorNameMaxLength = 120;

    private FieldNote()
    {
    }

    public Guid? JobId { get; private set; }

    public Guid? TicketId { get; private set; }

    public Guid? AuthorId { get; private set; }

    public string AuthorName { get; private set; } = string.Empty;

    public string Text { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>R7: a note on a job (<paramref name="jobId"/>) or a visit (<paramref name="ticketId"/>), one of them; the text is 1 to 500 characters after trimming.</summary>
    public static Result<FieldNote> Create(Guid? jobId, Guid? ticketId, Guid? authorId, string? authorName, string? text, DateTimeOffset now)
    {
        if ((jobId is null) == (ticketId is null))
        {
            throw new ArgumentException("A field note belongs to a job or to a visit, exactly one of them.");
        }

        var clean = text?.Trim();
        if (clean is not { Length: > 0 and <= TextMaxLength })
        {
            return FieldNoteErrors.Invalid;
        }

        var name = string.IsNullOrWhiteSpace(authorName) ? "—" : authorName.Trim();
        return new FieldNote
        {
            JobId = jobId,
            TicketId = ticketId,
            AuthorId = authorId,
            AuthorName = name.Length > AuthorNameMaxLength ? name[..AuthorNameMaxLength] : name,
            Text = clean,
            CreatedAt = now,
        };
    }
}
