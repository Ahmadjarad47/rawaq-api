using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Conversations.Commands.DeleteConversation;

internal sealed class DeleteConversationCommandHandler(IApplicationDbContext db, IUnitOfWork unitOfWork, IClock clock, IUserContext user, AssistantSettings settings)
    : ICommandHandler<DeleteConversationCommand>
{
    public async ValueTask<Result> Handle(DeleteConversationCommand command, CancellationToken cancellationToken)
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

        if (conversation.InFlightSince is { } since && clock.UtcNow - since < TimeSpan.FromMinutes(settings.StaleLockMinutes))
        {
            return AssistantErrors.Busy;
        }

        // The messages go with it (FK ON DELETE CASCADE).
        db.Conversations.Remove(conversation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
