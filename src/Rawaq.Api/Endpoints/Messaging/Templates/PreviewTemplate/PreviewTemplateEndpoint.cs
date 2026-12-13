using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Templates.Queries.PreviewTemplate;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.Templates.PreviewTemplate;

internal sealed class PreviewTemplateEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("message-templates/{code}/preview", async (string code, PreviewTemplateRequest r, ISender sender, CancellationToken ct) =>
                (await sender.Send(new PreviewTemplateQuery(code, r.Lang, r.Vars, r.BodyAr, r.BodyEn), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.SetupView)
            .WithTags(MessagingTags.Templates)
            .WithSummary("معاينة قالب بقيم تجريبية (setup.view): { body, length }")
            .WithDescription("lang: ar|en. vars اختياري (الناقص بياخد قيمة تجريبية). bodyAr/bodyEn اختياريان لمعاينة مسودة غير محفوظة.");
}
