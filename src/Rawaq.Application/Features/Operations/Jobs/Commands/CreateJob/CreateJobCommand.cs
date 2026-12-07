using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.CreateJob;

/// <summary>
/// R14 to R16: schedules a delivery or an installation of an order (status <c>planned</c>). The team must exist and be active (<c>Job.TeamNotFound</c>, <c>Job.TeamInactive</c>); the kind is the team kind and a different
/// <c>Kind</c> is <c>Job.KindMismatch</c>; the order must be active and at the stage the kind is scheduled at, 3 for a delivery and 4 for an installation (<c>Job.OrderNotReady</c>); one live job per order and kind
/// (<c>Job.AlreadyScheduled</c>, even for two requests at once: the order is locked and the unique index is the last guard); not on a Friday or Saturday (<c>Job.Weekend</c>). The address is the order site when missing.
/// </summary>
public sealed record CreateJobCommand(Guid? OrderId, Guid? TeamId, TeamKind? Kind, DateOnly? Date, JobWindow? Window, string? Address, string? Notes) : ICommand<JobResponse>, ITransactionalCommand;
