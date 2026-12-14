using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Tech.Common;

namespace Rawaq.Application.Features.Operations.Tech.Commands.CompleteTechVisit;

/// <summary>
/// Spec 17 R9, R6: completes a service visit of the technician's teams through the status change of part 19 (<c>done</c>, a resolution note of 3 to 500 characters, an optional amount) with If-Match;
/// a replayed <c>Key</c> answers the visit as it is.
/// </summary>
public sealed record CompleteTechVisitCommand(Guid Id, string? ResolutionNote, decimal? ChargeAmount, uint ExpectedVersion, Guid? Key) : ICommand<TechWrite<TechVisitResponse>>, ITransactionalCommand;
