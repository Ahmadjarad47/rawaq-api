using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Application.Features.Assistant.Questions.Common;
using Rawaq.Domain.Assistant;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Questions.Commands.AskQuestion;

internal sealed class AskQuestionCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IClock clock,
    IUserContext user,
    IAccessService access,
    IAssistantModel model,
    AssistantSettings settings,
    ToolCatalog catalog) : ICommandHandler<AskQuestionCommand, QuestionTurn>
{
    public async ValueTask<Result<QuestionTurn>> Handle(AskQuestionCommand command, CancellationToken cancellationToken)
    {
        // R1: refused before anything is written.
        if (!model.IsEnabled)
        {
            return AssistantErrors.Disabled;
        }

        if (user.UserId is not { } userId || await access.GetAsync(userId, cancellationToken) is not { } rights)
        {
            return AssistantErrors.SignedOut;
        }

        var loaded = await ConversationAccess.LoadOwnAsync(db, command.ConversationId, userId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded.Error;
        }

        // R7: questions asked today (Kuwait) in any of the user's chats.
        var today = clock.Today;
        if (await AssistantQuota.UsedTodayAsync(db, userId, today, cancellationToken) >= settings.DailyQuestionsPerUser)
        {
            return AssistantErrors.DailyLimit;
        }

        var conversation = loaded.Value;
        var now = clock.UtcNow;
        var text = command.Text!.Trim();
        var begun = conversation.Begin(text, now, settings.MaxQuestionsPerConversation, settings.StaleLock);
        if (begun.IsFailure)
        {
            return begun.Error;
        }

        var number = begun.Value;
        // Stored tool results of tools the user may no longer use are not replayed to the model.
        var history = catalog.WithoutWithdrawnResults(await LoadHistoryAsync(conversation.Id, Conversation.UserSeq(number), cancellationToken), rights);
        var question = new ModelMessage(ModelMessage.User, [new TextBlock(AssistantPrompt.Context(today, user.UserName) + "\n\n" + text)]);
        var stored = ConversationMessage.Question(conversation.Id, number, text, ModelTurnsJson.Serialize([question]), now);
        db.ConversationMessages.Add(stored);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // R4: another question of this chat took the lock first (xmin changed, or the same message number was stored).
            return AssistantErrors.Busy;
        }

        return new QuestionTurn(conversation.Id, number, stored.Id, Guid.CreateVersion7(), userId, user.UserName, today, rights, [.. history, question]);
    }

    /// <summary>
    /// The earlier turns to replay, exactly as stored: every question, and the answers that completed. A failed or interrupted answer is left out (it may end in a tool call
    /// without its result); its question stays, and the API joins two consecutive user turns.
    /// </summary>
    private async Task<List<ModelMessage>> LoadHistoryAsync(Guid conversationId, int beforeSeq, CancellationToken cancellationToken)
    {
        var rows = await db.ConversationMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Seq < beforeSeq && (m.Role == MessageRole.User || m.Status == MessageStatus.Complete))
            .OrderBy(m => m.Seq)
            .Select(m => m.Blocks)
            .ToListAsync(cancellationToken);
        return [.. rows.SelectMany(ModelTurnsJson.Parse)];
    }
}
