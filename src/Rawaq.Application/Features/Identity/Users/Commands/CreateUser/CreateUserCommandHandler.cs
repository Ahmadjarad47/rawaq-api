using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Users.Commands.CreateUser;

internal sealed class CreateUserCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    UserGuards guards,
    IAuditTrail audit,
    IClock clock) : ICommandHandler<CreateUserCommand, CreatedUserResponse>
{
    private const string DefaultAvatarColor = "#7b7476";

    public async ValueTask<Result<CreatedUserResponse>> Handle(CreateUserCommand command, CancellationToken cancellationToken)
    {
        if (!EmailRules.IsValid(command.Email))
        {
            return UserErrors.EmailInvalid;
        }

        var email = EmailRules.Normalize(command.Email);
        if (await db.Users.AnyAsync(u => u.Email == email && u.DeletedAt == null, cancellationToken))
        {
            return UserErrors.EmailTaken;
        }

        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == command.RoleId, cancellationToken);
        if (role is null)
        {
            return RoleErrors.NotFound;
        }

        if (await guards.EnsureWithinOwnPermissionsAsync(role.Mask, cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond.Error;
        }

        var temporary = PasswordPolicy.GenerateTemporary();
        var user = User.Create(
            email,
            command.Name,
            command.NameEn ?? string.Empty,
            command.Phone ?? string.Empty,
            string.IsNullOrEmpty(command.AvatarColor) ? DefaultAvatarColor : command.AvatarColor,
            role,
            command.Department ?? string.Empty,
            command.JobTitle ?? string.Empty,
            command.Notes,
            command.Invite,
            hasher.Hash(temporary),
            clock.UtcNow);
        db.Users.Add(user);

        audit.Security("user.create", user.Name, $"إنشاء مستخدم بدور {role.Name}");
        if (command.Invite)
        {
            audit.Security("user.invite", user.Email, "دعوة مستخدم جديد");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CreatedUserResponse(user.ToDetail(), temporary);
    }
}
