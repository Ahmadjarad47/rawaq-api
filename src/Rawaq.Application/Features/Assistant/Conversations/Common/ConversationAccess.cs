using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Common;

/// <summary>R2: loads a conversation only for its owner; anyone else gets <c>Assistant.ConversationNotFound</c>.</summary>
internal static class ConversationAccess
{
    public static async Task<Result<Conversation>> LoadOwnAsync(IApplicationDbContext db, Guid id, Guid? userId, CancellationToken cancellationToken)
    {
        var conversation = userId is { } owner
            ? await db.Conversations.FirstOrDefaultAsync(c => c.Id == id && c.UserId == owner, cancellationToken)
            : null;
        return conversation is null ? AssistantErrors.ConversationNotFound : conversation;
    }
}
