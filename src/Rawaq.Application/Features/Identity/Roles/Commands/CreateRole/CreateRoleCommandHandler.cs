using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Commands.CreateRole;

internal sealed class CreateRoleCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit)
    : ICommandHandler<CreateRoleCommand, RoleResponse>
{
    public async ValueTask<Result<RoleResponse>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        if (await db.NameTakenAsync(command.Name, null, cancellationToken))
        {
            return RoleErrors.NameTaken;
        }

        if (await guards.EnsureWithinOwnPermissionsAsync(PermissionMask.From(command.Permissions), cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond.Error;
        }

        var taken = await db.Roles.Select(r => r.Code).ToListAsync(cancellationToken);
        var role = Role.Create(
            RoleCode.From(command.NameEn, taken),
            command.Name,
            command.NameEn ?? string.Empty,
            command.Description ?? string.Empty,
            command.Color,
            command.Permissions);
        db.Roles.Add(role);

        audit.Security("role.create", role.Name, "إنشاء دور جديد");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return role.ToResponse(0);
    }
}
