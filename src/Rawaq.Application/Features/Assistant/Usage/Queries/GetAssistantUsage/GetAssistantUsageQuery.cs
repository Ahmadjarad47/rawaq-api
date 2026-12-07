using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Assistant.Usage.Common;

namespace Rawaq.Application.Features.Assistant.Usage.Queries.GetAssistantUsage;

/// <summary>The questions and tokens of every user between two Kuwait days (inclusive, up to 366 days; the current month by default), to watch the cost.</summary>
public sealed record GetAssistantUsageQuery(DateOnly? From, DateOnly? To) : IQuery<AssistantUsageResponse>
{
    public const int MaxDays = 366;
}
