namespace Rawaq.Application.Abstractions.Notifications;

/// <summary>A message template as a part registers it in code: the code, the part that owns it, the texts, the variables the texts may use and (optional) the e-mail subject.</summary>
public sealed record TemplateDefinition(
    string Code,
    int OwnerPart,
    LocalizedText Name,
    LocalizedText Body,
    IReadOnlyList<string> Variables,
    LocalizedText? EmailSubject = null);
