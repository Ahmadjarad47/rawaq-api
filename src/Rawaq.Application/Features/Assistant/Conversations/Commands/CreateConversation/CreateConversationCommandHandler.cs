using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Commands.CreateConversation;

internal sealed class CreateConversationCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock, IUserContext user)
    : ICommandHandler<CreateConversationCommand, ConversationListItem>
{
    public async ValueTask<Result<ConversationListItem>> Handle(CreateConversationCommand command, CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
        {
            return AssistantErrors.SignedOut;
        }

        var created = Conversation.Create(userId, command.Title, clock.UtcNow);
        if (created.IsFailure)
        {
            return created.Error;
        }

        db.Conversations.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ConversationListItem.From(created.Value);
    }
}
