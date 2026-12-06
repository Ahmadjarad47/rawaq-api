using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Queries.GetDepartments;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.GetDepartments;

internal sealed class GetDepartmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("users/departments", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetDepartmentsQuery(), ct)).ToHttpResult())
            .RequireAuthorization(Permissions.UsersView)
            .WithTags(IdentityTags.Users)
            .WithSummary("أقسام المستخدمين مرتّبة (للفلتر)");
}
