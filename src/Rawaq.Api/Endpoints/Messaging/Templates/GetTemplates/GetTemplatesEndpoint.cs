using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Messaging.Templates.Queries.GetTemplates;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Messaging.Templates.GetTemplates;

internal sealed class GetTemplatesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("message-templates", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetTemplatesQuery(), ct)).ToHttpResult())
            .RequireAuthorization($"{Permissions.CustomersView}|{Permissions.SetupView}")
            .WithTags(MessagingTags.Templates)
            .WithSummary("قوالب الرسائل (customers.view أو setup.view)")
            .WithDescription("كل صف: code, ownerPart, name{ar,en}, bodyAr, bodyEn, emailSubjectAr, emailSubjectEn, whatsappTemplateName, variables, active, version.");
}
