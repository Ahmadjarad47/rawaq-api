using Mediator;
using Rawaq.Api.Infrastructure;
using Rawaq.Application.Features.Identity.Users.Commands.CreateUser;
using Rawaq.Domain.Identity;

namespace Rawaq.Api.Endpoints.Identity.Users.CreateUser;

internal sealed class CreateUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("users", async (CreateUserRequest r, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(
                    new CreateUserCommand(r.Name, r.NameEn, r.Email, r.Phone, r.Department, r.JobTitle, r.RoleId, r.Notes, r.AvatarColor, r.Invite), ct))
                    .ToCreatedETagResult(response, c => c.User.Version, c => $"/api/v1/users/{c.User.Id}"))
            .RequireAuthorization(Permissions.UsersCreate)
            .WithTags(IdentityTags.Users)
            .WithSummary("إنشاء مستخدم: يرجع {user, tempPassword} (كلمة السر المؤقتة تظهر مرة وحدة)");
}
