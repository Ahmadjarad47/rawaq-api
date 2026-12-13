using Rawaq.Application.Abstractions.Notifications;
using Rawaq.Application.Features.Messaging.Common;

namespace Rawaq.Application.Features.Messaging.Templates.Common;

/// <summary>A message template as the admin edits it. <c>Version</c> is the ETag.</summary>
public sealed record TemplateResponse(
    string Code, int OwnerPart, LocalizedText Name, string BodyAr, string BodyEn, string? EmailSubjectAr, string? EmailSubjectEn, string? WhatsappTemplateName,
    IReadOnlyList<string> Variables, bool Active, uint Version)
{
    public static TemplateResponse From(TemplateSnapshot t) =>
        new(t.Code, t.OwnerPart, new LocalizedText(t.NameAr, t.NameEn), t.BodyAr, t.BodyEn, t.EmailSubjectAr, t.EmailSubjectEn, t.WhatsappTemplateName, t.Variables, t.Active, t.Version);
}
