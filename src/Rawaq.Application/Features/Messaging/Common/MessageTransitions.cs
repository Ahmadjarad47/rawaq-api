using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Common;

/// <summary>The shared body of mark-sent, cancel and retry: find, check the ETag, check who may act (R14), move the state (R13), save.</summary>
internal sealed class MessageTransitions(IApplicationDbContext db, IUnitOfWork unitOfWork, MessageAccess access)
{
    public async Task<Result<MessageDetail>> ApplyAsync(Guid id, uint expectedVersion, bool ownerMay, Func<OutboundMessage, Result> move, CancellationToken cancellationToken)
    {
        var message = await db.OutboundMessages.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message is null)
        {
            return MessageErrors.NotFound;
        }

        if (!await access.CanActAsync(message, ownerMay, cancellationToken))
        {
            return MessageErrors.Forbidden;
        }

        if (!message.HasVersion(expectedVersion))
        {
            return Error.StaleVersion;
        }

        if (move(message) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await message.ToDetailAsync(db, cancellationToken);
    }
}
