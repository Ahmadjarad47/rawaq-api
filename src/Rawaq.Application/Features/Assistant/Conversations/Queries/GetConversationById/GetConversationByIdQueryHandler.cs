using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Queries.GetConversationById;

internal sealed class GetConversationByIdQueryHandler(IApplicationDbContext db, IUserContext user) : IQueryHandler<GetConversationByIdQuery, ConversationResponse>
{
    public async ValueTask<Result<ConversationResponse>> Handle(GetConversationByIdQuery query, CancellationToken cancellationToken)
    {
        var owner = user.UserId ?? Guid.Empty;
        var conversation = await db.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == query.Id && c.UserId == owner, cancellationToken);
        if (conversation is null)
        {
            return AssistantErrors.ConversationNotFound;
        }

        // The model blocks are never read here: only what people see.
        var messages = await db.ConversationMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id)
            .OrderBy(m => m.Seq)
            .Select(m => new { m.Id, m.Seq, m.Role, m.Text, m.Tools, m.Status, m.CreatedAt })
            .ToListAsync(cancellationToken);

        return new ConversationResponse(
            conversation.Id,
            conversation.Title,
            conversation.QuestionCount,
            conversation.CreatedAt,
            conversation.Version,
            [.. messages.Select(m => new MessageResponse(m.Id, m.Seq, m.Role, m.Text, ToolSummaries.Parse(m.Tools), m.Status, m.CreatedAt))]);
    }
}
