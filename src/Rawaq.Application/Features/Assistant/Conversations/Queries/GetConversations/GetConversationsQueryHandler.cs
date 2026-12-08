using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Common.Pagination;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Queries.GetConversations;

internal sealed class GetConversationsQueryHandler(IApplicationDbContext db, IUserContext user) : IQueryHandler<GetConversationsQuery, CursorPage<ConversationListItem>>
{
    public async ValueTask<Result<CursorPage<ConversationListItem>>> Handle(GetConversationsQuery query, CancellationToken cancellationToken)
    {
        var owner = user.UserId ?? Guid.Empty;
        var limit = Math.Clamp(query.Limit ?? GetConversationsQuery.DefaultLimit, 1, GetConversationsQuery.MaxLimit);
        var page = await db.Conversations.AsNoTracking()
            .Where(c => c.UserId == owner)
            .ToCursorPageAsync(query.After, limit, c => c.LastMessageAt, c => c.Id, cancellationToken);
        if (page.IsFailure)
        {
            return page.Error;
        }

        return new CursorPage<ConversationListItem>([.. page.Value.Items.Select(ConversationListItem.From)], page.Value.NextCursor, page.Value.HasMore);
    }
}
