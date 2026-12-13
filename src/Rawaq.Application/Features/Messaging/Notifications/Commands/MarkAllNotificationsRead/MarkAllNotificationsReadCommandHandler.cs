using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Notifications.Commands.MarkAllNotificationsRead;

internal sealed class MarkAllNotificationsReadCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, NotificationVisibility visibility, IClock clock) : ICommandHandler<MarkAllNotificationsReadCommand>
{
    public async ValueTask<Result> Handle(MarkAllNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        if (await visibility.ScopeAsync(cancellationToken) is not { } scope)
        {
            return Error.Unauthorized("Auth.Unauthorized", "سجّل الدخول أولاً.");
        }

        var userId = scope.UserId;
        var unread = visibility.Visible(db.Notifications.AsNoTracking(), scope)
            .Where(n => !db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
        if (command.Before is { } before)
        {
            unread = unread.Where(n => n.CreatedAt <= before);
        }

        var ids = await unread.Select(n => n.Id).ToListAsync(cancellationToken);
        if (ids.Count == 0)
        {
            return Result.Success();
        }

        var now = clock.UtcNow;
        db.NotificationReads.AddRange(ids.Select(id => new NotificationRead(id, userId, now)));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
