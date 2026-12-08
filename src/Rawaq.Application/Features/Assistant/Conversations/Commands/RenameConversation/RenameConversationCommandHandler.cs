using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Commands.RenameConversation;

internal sealed class RenameConversationCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock, IUserContext user)
    : ICommandHandler<RenameConversationCommand, ConversationListItem>
{
    public async ValueTask<Result<ConversationListItem>> Handle(RenameConversationCommand command, CancellationToken cancellationToken)
    {
        var loaded = await ConversationAccess.LoadOwnAsync(db, command.Id, user.UserId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        var conversation = loaded.Value;
        if (!conversation.HasVersion(command.ExpectedVersion))
        {
            return Error.StaleVersion;
        }

        if (conversation.Rename(command.Title, clock.UtcNow) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ConversationListItem.From(conversation);
    }
}
