using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Jobs.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.UpdateJob;

/// <summary>
/// R16 and R20: changes the team, day, window, address and notes of a job that is not done (If-Match; <c>Job.NotEditable</c> for a done one). The order and the kind stay: the new team must be of the same kind
/// (<c>Job.KindMismatch</c>) and, when it changes, active. Not on a Friday or Saturday (<c>Job.Weekend</c>).
/// </summary>
public sealed record UpdateJobCommand(Guid Id, Guid? TeamId, DateOnly? Date, JobWindow? Window, string? Address, string? Notes, uint ExpectedVersion) : ICommand<JobResponse>;
