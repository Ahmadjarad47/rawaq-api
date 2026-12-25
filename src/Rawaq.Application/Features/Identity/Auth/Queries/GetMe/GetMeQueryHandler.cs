using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Identity.Auth.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Identity;

namespace Rawaq.Application.Features.Identity.Auth.Queries.GetMe;

internal sealed class GetMeQueryHandler(IApplicationDbContext db, IUserContext userContext, IMfaPolicy mfaPolicy) : IQueryHandler<GetMeQuery, MeResponse>
{
    public async ValueTask<Result<MeResponse>> Handle(GetMeQuery query, CancellationToken cancellationToken)
    {
        if (userContext.UserId is not { } userId)
        {
            return UserErrors.NotFound;
        }

        var user = await db.Users.AsNoTracking()
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(u => u.Overrides)
            .FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null, cancellationToken);
        return user is null ? UserErrors.NotFound : user.ToMe(userContext.SessionId, mfaPolicy);
    }
}
