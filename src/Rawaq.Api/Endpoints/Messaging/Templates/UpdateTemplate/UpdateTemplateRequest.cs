namespace Rawaq.Api.Endpoints.Messaging.Templates.UpdateTemplate;

/// <summary>The editable part of a template: the texts, the e-mail subjects, the approved WhatsApp template name and the active flag.</summary>
public sealed record UpdateTemplateRequest(string? BodyAr, string? BodyEn, string? EmailSubjectAr, string? EmailSubjectEn, string? WhatsappTemplateName, bool Active);
