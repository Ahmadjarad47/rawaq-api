using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Activities.Common;

/// <summary>One activity line as the dashboard shows it.</summary>
public sealed record ActivityItem(Guid Id, DateTimeOffset At, ActivityKind Kind, string Text, string? TextEn, string? Ref, string? Topic, Guid? EntityId);
