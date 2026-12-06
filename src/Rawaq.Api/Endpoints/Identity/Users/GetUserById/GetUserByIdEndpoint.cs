using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Queries.GetUserById;

namespace Rawaq.Api.Endpoints.Identity.Users.GetUserById;

internal sealed class GetUserByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("users/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetUserByIdQuery(id), ct)).ToETagResult(response, u => u.Version))
            .WithTags(IdentityTags.Users)
            .WithSummary("مستخدم واحد مع الاستثناءات والصلاحيات الفعّالة (يحتاج users.view أو أن يكون ملفك أنت)");
}
