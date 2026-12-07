using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Common;

/// <summary>An order waiting for a job: active at stage 3 (a delivery is next) or 4 (an installation is next) with no live job of that kind.</summary>
public sealed record ReadyToScheduleRow(Guid OrderId, string OrderNo, string CustomerName, string Site, DateOnly DueDate, int Stage, TeamKind Kind);
