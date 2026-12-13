using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Templates.Common;

namespace Rawaq.Application.Features.Messaging.Templates.Commands.UpdateTemplate;

/// <summary>R6, R7: the texts, the e-mail subjects, the approved WhatsApp template name and the active flag (If-Match). The code, name and variables are fixed in code.</summary>
public sealed record UpdateTemplateCommand(
    string Code, string? BodyAr, string? BodyEn, string? EmailSubjectAr, string? EmailSubjectEn, string? WhatsappTemplateName, bool Active, uint ExpectedVersion) : ICommand<TemplateResponse>;
