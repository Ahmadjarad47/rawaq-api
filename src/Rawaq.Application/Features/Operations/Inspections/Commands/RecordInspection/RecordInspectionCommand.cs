using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Operations.Inspections.Common;
using Rawaq.Domain.Operations;

namespace Rawaq.Application.Features.Operations.Inspections.Commands.RecordInspection;

/// <summary>
/// R8 to R12: records a quality inspection of an active order at stage 2 (<c>Inspection.OrderNotInQuality</c> otherwise). At least one result, no repeated item, every item code a check item
/// (<c>Inspection.NoResults</c>, <c>Inspection.DuplicateItem</c>, <c>Inspection.UnknownItem</c>). The defects are counted by the server; a missing <c>Outcome</c> is suggested from them (0 pass, 1 or 2 rework, more
/// reject). In the same transaction the order moves to the stage of the outcome through the order stage service (pass 3, rework 1, reject stays 2) and the <c>quality</c> activity line is written.
/// An inspection is never edited or deleted.
/// </summary>
public sealed record RecordInspectionCommand(
    Guid? OrderId,
    DateOnly? Date,
    string? Inspector,
    InspectionOutcome? Outcome,
    string? Notes,
    IReadOnlyList<InspectionResultInput>? Results) : ICommand<RecordInspectionResponse>, ITransactionalCommand;
