namespace Rawaq.Api.Endpoints.Messaging.Templates.PreviewTemplate;

/// <summary>The language, the variables to fill (the others get sample values) and, optionally, an unsaved draft text to render instead of the stored one.</summary>
public sealed record PreviewTemplateRequest(string Lang, Dictionary<string, string>? Vars, string? BodyAr, string? BodyEn);
