using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Common;
using Rawaq.Application.Features.Messaging.Messages.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Messaging;

namespace Rawaq.Application.Features.Messaging.Messages.Queries.GetMessageById;

internal sealed class GetMessageByIdQueryHandler(IApplicationDbContext db, MessageAccess access) : IQueryHandler<GetMessageByIdQuery, MessageDetail>
{
    public async ValueTask<Result<MessageDetail>> Handle(GetMessageByIdQuery query, CancellationToken cancellationToken)
    {
        var message = await db.OutboundMessages.AsNoTracking().FirstOrDefaultAsync(m => m.Id == query.Id, cancellationToken);
        if (message is null)
        {
            return MessageErrors.NotFound;
        }

        return await access.CanViewAsync(message, cancellationToken) ? await message.ToDetailAsync(db, cancellationToken) : MessageErrors.Forbidden;
    }
}
