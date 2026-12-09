using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Application.Features.Identity.Users.Queries.ExportUsers;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.ExportUsers;

internal sealed class ExportUsersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("users/export", async (
                string? q, Guid? roleId, string? status, string? department, string? sort, string? format, ISender sender, CancellationToken ct) =>
            {
                var parsed = KebabCaseEnum.ParseQuery<UserStatus>(status, "status", out var problem);
                return problem ?? (await sender.Send(new ExportUsersQuery(new UserFilter(q, roleId, parsed, department, sort), format), ct)).ToExportResult();
            })
            .RequireAuthorization(Permissions.UsersExport)
            .WithTags(IdentityTags.Users)
            .WithSummary("تصدير المستخدمين CSV أو Excel (format=xlsx) (نفس فلاتر القائمة)");
}
