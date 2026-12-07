using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Crm.Activities.Common;

namespace Rawaq.Application.Features.Crm.Activities.Queries.GetActivityById;

/// <summary>One activity line, for the dashboard when a live event arrives and it wants to add the line on top. Not cached.</summary>
public sealed record GetActivityByIdQuery(Guid Id) : IQuery<ActivityItem>;
