using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Application.Features.Identity.Users.Queries.GetUsers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.GetUsers;

internal sealed class GetUsersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("users", async (
                string? q, Guid? roleId, string? status, string? department, string? sort, int? page, int? pageSize,
                ISender sender, CancellationToken ct) =>
            {
                var parsed = KebabCaseEnum.ParseQuery<UserStatus>(status, "status", out var problem);
                if (problem is not null)
                {
                    return problem;
                }

                var filter = new UserFilter(q, roleId, parsed, department, sort);
                return (await sender.Send(new GetUsersQuery(filter, page ?? 1, pageSize ?? 50), ct)).ToHttpResult();
            })
            .RequireAuthorization(Permissions.UsersView)
            .WithTags(IdentityTags.Users)
            .WithSummary("قائمة المستخدمين (صفحات). الفرز: name, role, status, lastLogin, createdAt؛ أو -field للتنازلي")
            .WithDescription("البحث الحر q: الاسم والبريد والوظيفة والقسم وأرقام الهاتف. نتيجة البحث لا تُخزَّن بالكاش.");
}
