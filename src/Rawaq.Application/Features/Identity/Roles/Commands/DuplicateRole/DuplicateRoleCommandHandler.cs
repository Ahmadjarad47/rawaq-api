using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Auditing;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Roles.Common;
using Rawaq.Application.Features.Identity.Users.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Roles.Commands.DuplicateRole;

internal sealed class DuplicateRoleCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, UserGuards guards, IAuditTrail audit)
    : ICommandHandler<DuplicateRoleCommand, RoleResponse>
{
    public async ValueTask<Result<RoleResponse>> Handle(DuplicateRoleCommand command, CancellationToken cancellationToken)
    {
        var source = await db.Roles.AsNoTracking().Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == command.Id, cancellationToken);
        if (source is null)
        {
            return RoleErrors.NotFound;
        }

        if (await guards.EnsureWithinOwnPermissionsAsync(source.Mask, cancellationToken) is { IsFailure: true } beyond)
        {
            return beyond.Error;
        }

        var name = await UniqueNameAsync(source.Name, cancellationToken);
        var taken = await db.Roles.Select(r => r.Code).ToListAsync(cancellationToken);
        var copy = source.Duplicate(RoleCode.From($"{source.NameEn} copy", taken), name);
        db.Roles.Add(copy);

        audit.Security("role.create", copy.Name, $"نسخ الدور {source.Name}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return copy.ToResponse(0);
    }

    /// <summary>The name plus the copy suffix; a counter is added when that name is taken, and the result is cut to the name limit.</summary>
    private async Task<string> UniqueNameAsync(string name, CancellationToken cancellationToken)
    {
        string Fit(string suffix) => (name.Length + suffix.Length > Role.NameMaxLength ? name[..(Role.NameMaxLength - suffix.Length)] : name) + suffix;

        var candidate = Fit(Role.DuplicateSuffix);
        for (var n = 2; await db.NameTakenAsync(candidate, null, cancellationToken); n++)
        {
            candidate = Fit($" (نسخة {n})");
        }

        return candidate;
    }
}
