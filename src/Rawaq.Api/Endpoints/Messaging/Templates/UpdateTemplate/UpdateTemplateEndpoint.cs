using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Templates.Commands.UpdateTemplate;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.Templates.UpdateTemplate;

internal sealed class UpdateTemplateEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("message-templates/{code}", async (string code, UpdateTemplateRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
                http.Request.ReadIfMatch(out var problem) is not { } version
                    ? problem!
                    : (await sender.Send(new UpdateTemplateCommand(code, r.BodyAr, r.BodyEn, r.EmailSubjectAr, r.EmailSubjectEn, r.WhatsappTemplateName, r.Active, version), ct))
                        .ToETagResult(http.Response, t => t.Version))
            .RequireAuthorization(Permissions.SetupEdit)
            .WithTags(MessagingTags.Templates)
            .WithSummary("تعديل نص قالب وحالته (setup.edit، If-Match)")
            .WithDescription("النص بالعربي والإنجليزي من 1 إلى 1000 حرف وكل {متغير} من variables القالب. 400 MessageTemplate.Invalid مع failedRules (bodyAr, bodyEn, emailSubject, whatsappTemplateName, unknownVariable:x). 404 MessageTemplate.NotFound.");
}
