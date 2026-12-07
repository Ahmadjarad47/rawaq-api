using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.UpdateUser;

internal sealed class UpdateUserCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit)
    : ICommandHandler<UpdateUserCommand, UserDetail>
{
    public async ValueTask<Result<UserDetail>> Handle(UpdateUserCommand command, CancellationToken cancellationToken)
    {
        var loaded = await db.LoadForUpdateAsync(command.Id, command.ExpectedVersion, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var user = loaded.Value;
        if (await guards.EnsureCanManageAsync(user, cancellationToken) is { IsFailure: true } cannotManage)
        {
            return cannotManage.Error;
        }

        if (!EmailRules.IsValid(command.Email))
        {
            return UserErrors.EmailInvalid;
        }

        var email = EmailRules.Normalize(command.Email);
        if (email != user.Email && await db.Users.AnyAsync(u => u.Id != user.Id && u.Email == email && u.DeletedAt == null, cancellationToken))
        {
            return UserErrors.EmailTaken;
        }

        var details = "تعديل بيانات المستخدم";
        if (command.RoleId != user.RoleId)
        {
            var changed = await ChangeRoleAsync(user, command.RoleId, cancellationToken);
            if (changed.IsFailure)
            {
                return changed.Error;
            }

            details = changed.Value;
        }

        user.UpdateProfile(
            email,
            command.Name,
            command.NameEn ?? string.Empty,
            command.Phone ?? string.Empty,
            string.IsNullOrEmpty(command.AvatarColor) ? user.AvatarColor : command.AvatarColor,
            command.Department ?? string.Empty,
            command.JobTitle ?? string.Empty,
            command.Notes);

        audit.Security("user.update", user.Name, details);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.ToDetail();
    }

    /// <summary>Needs <c>users.approve</c>; not yourself (R10); within your own permissions (R11); never the last active owner (R9).</summary>
    private async Task<Result<string>> ChangeRoleAsync(User user, Guid roleId, CancellationToken cancellationToken)
    {
        if (!await guards.HasPermissionAsync(Permissions.UsersApprove, cancellationToken))
        {
            return IdentityErrors.Forbidden;
        }

        if (guards.EnsureNotSelf(user.Id) is { IsFailure: true } self)
        {
            return self.Error;
        }

        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound;
        }

        if (await guards.EnsureWithinOwnPermissionsAsync(role.Mask, cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond.Error;
        }

        if (!role.IsSystem && await guards.EnsureNotLastActiveOwnerAsync(user, cancellationToken) is { IsFailure: true } last)
        {
            return last.Error;
        }

        var from = user.Role.Name;
        user.ChangeRole(role);
        return $"تغيير الدور من {from} إلى {role.Name}";
    }
}
