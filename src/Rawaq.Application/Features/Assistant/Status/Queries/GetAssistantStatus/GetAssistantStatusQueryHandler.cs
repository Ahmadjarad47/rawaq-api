using Rawaq.Application.Abstractions.Assistant;
using Rawaq.Application.Abstractions.Authentication;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Assistant.Conversations.Common;
using Rawaq.Application.Features.Assistant.Status.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Assistant.Status.Queries.GetAssistantStatus;

internal sealed class GetAssistantStatusQueryHandler(IAssistantModel model, AssistantSettings settings, IApplicationDbContext db, IUserContext user, IClock clock)
    : IQueryHandler<GetAssistantStatusQuery, AssistantStatusResponse>
{
    public async ValueTask<Result<AssistantStatusResponse>> Handle(GetAssistantStatusQuery query, CancellationToken cancellationToken)
    {
        var used = user.UserId is { } userId ? await AssistantQuota.UsedTodayAsync(db, userId, clock.Today, cancellationToken) : 0;
        return new AssistantStatusResponse(
            model.IsEnabled,
            model.IsEnabled ? model.ModelName : null,
            new AssistantLimitsResponse(settings.DailyQuestionsPerUser, used, settings.MaxQuestionsPerConversation));
    }
}
