using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.UpdateUser;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.UpdateUser;

internal sealed class UpdateUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut("users/{id:guid}", async (Guid id, UpdateUserRequest r, HttpContext http, ISender sender, CancellationToken ct) =>
            {
                if (http.Request.ReadIfMatch(out var problem) is not { } version)
                {
                    return problem!;
                }

                return (await sender.Send(
                    new UpdateUserCommand(id, r.Name, r.NameEn, r.Email, r.Phone, r.Department, r.JobTitle, r.RoleId, r.Notes, r.AvatarColor, version), ct))
                    .ToETagResult(http.Response, u => u.Version);
            })
            .RequireAuthorization(Permissions.UsersEdit)
            .WithTags(IdentityTags.Users)
            .WithSummary("تعديل مستخدم (If-Match). تغيير الدور يحتاج كمان users.approve");
}
