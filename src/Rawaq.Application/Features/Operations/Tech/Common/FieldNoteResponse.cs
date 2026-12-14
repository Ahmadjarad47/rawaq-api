namespace Rawaq.Application.Features.Operations.Tech.Common;

/// <summary>A field note (spec 17 R7); <c>Mine</c> when the caller wrote it.</summary>
public sealed record FieldNoteResponse(Guid Id, string Text, string AuthorName, DateTimeOffset CreatedAt, bool Mine);
