namespace Rawaq.Application.Features.Messaging.Templates.Common;

/// <summary>A template rendered with sample values: the text and its length (the limit is 1000).</summary>
public sealed record PreviewResponse(string Body, int Length);
