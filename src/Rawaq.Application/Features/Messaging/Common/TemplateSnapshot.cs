using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>A template as the cache and the screens hold it (flat, so it serialises).</summary>
public sealed record TemplateSnapshot(
    Guid Id, string Code, short OwnerPart, string NameAr, string NameEn, string BodyAr, string BodyEn, string? EmailSubjectAr, string? EmailSubjectEn,
    string? WhatsappTemplateName, string[] Variables, bool Active, uint Version)
{
    public static TemplateSnapshot From(MessageTemplate t) =>
        new(t.Id, t.Code, t.OwnerPart, t.NameAr, t.NameEn, t.BodyAr, t.BodyEn, t.EmailSubjectAr, t.EmailSubjectEn, t.WhatsappTemplateName, t.Variables, t.Active, t.Version);

    public string BodyFor(string lang) => lang == "en" ? BodyEn : BodyAr;

    public string? SubjectFor(string lang) => lang == "en" ? EmailSubjectEn : EmailSubjectAr;
}
