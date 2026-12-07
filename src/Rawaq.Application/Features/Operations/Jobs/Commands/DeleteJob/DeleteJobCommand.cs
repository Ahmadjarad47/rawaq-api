using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Operations.Jobs.Commands.DeleteJob;

/// <summary>R20: deletes a planned or a failed job (If-Match). An on-the-way or done job stays (<c>Job.NotDeletable</c>).</summary>
public sealed record DeleteJobCommand(Guid Id, uint ExpectedVersion) : ICommand;
