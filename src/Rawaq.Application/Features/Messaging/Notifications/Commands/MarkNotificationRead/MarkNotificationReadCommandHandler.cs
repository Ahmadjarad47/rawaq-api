using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Notifications.Commands.MarkNotificationRead;

internal sealed class MarkNotificationReadCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, NotificationVisibility visibility, IClock clock) : ICommandHandler<MarkNotificationReadCommand>
{
    public async ValueTask<Result> Handle(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        if (await visibility.ScopeAsync(cancellationToken) is not { } scope)
        {
            return Error.Unauthorized("Auth.Unauthorized", "سجّل الدخول أولاً.");
        }

        if (!await visibility.Visible(db.Notifications.AsNoTracking(), scope).AnyAsync(n => n.Id == command.Id, cancellationToken))
        {
            return NotificationErrors.NotFound;
        }

        var userId = scope.UserId;
        if (!await db.NotificationReads.AnyAsync(r => r.NotificationId == command.Id && r.UserId == userId, cancellationToken))
        {
            db.NotificationReads.Add(new NotificationRead(command.Id, userId, clock.UtcNow));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
