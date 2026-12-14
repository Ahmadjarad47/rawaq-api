namespace Rawaq.Api.Endpoints.Operations.Tech.Common;

/// <summary>The body of a field note: the text (1 to 500 characters).</summary>
public sealed record FieldNoteRequest(string? Text);
