using Microsoft.EntityFrameworkCore;
using Rawaq.Application.Abstractions.Activity;
using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.MasterData;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Sales;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Operations.Common;
using Rawaq.Application.Features.Operations.Inspections.Common;
using Rawaq.Application.Features.Sales.Orders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Crm;
using Rawaq.Domain.MasterData;
using Rawaq.Domain.Operations;
using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Operations.Inspections.Commands.RecordInspection;

internal sealed class RecordInspectionCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    IOrderStageService stages,
    IActivityLog activity,
    IMasterDataReader masterData,
    IClock clock) : ICommandHandler<RecordInspectionCommand, RecordInspectionResponse>
{
    public async ValueTask<Result<RecordInspectionResponse>> Handle(RecordInspectionCommand command, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var orderId = command.OrderId!.Value;
        var draft = new InspectionDraft(
            orderId,
            command.Date ?? today,
            command.Inspector,
            command.Outcome,
            command.Notes,
            [.. (command.Results ?? []).Select(r => new InspectionResultDraft(r.ItemCode, r.Pass, r.Note))]);
        if (Inspection.Validate(draft, today) is { IsFailure: true } invalid)
        {
            return invalid.Error;
        }

        // R8: the order lock (the one the stage service takes) first, so two inspections of one order, or an inspection and a stage change, run one after the other and each sees the stage the other left.
        await locks.AcquireAsync(OrderLocks.For(orderId), cancellationToken);
        var order = await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => new { o.No, o.Status, o.Stage }).FirstOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return InspectionErrors.OrderNotFound;
        }

        if (!OrderRules.IsActive(order.Status) || order.Stage != InspectionRules.QualityStage)
        {
            return InspectionErrors.OrderNotInQuality;
        }

        // R9: every code is a check item (the foreign key says the same, this answers with the right error instead of a conflict).
        var codes = draft.Results.Select(r => r.ItemCode!.Trim()).ToList();
        var known = await db.Lookups.AsNoTracking().CountAsync(l => l.Kind == LookupKinds.CheckItem && codes.Contains(l.Code), cancellationToken);
        if (known != codes.Count)
        {
            return InspectionErrors.UnknownItem;
        }

        var recorded = Inspection.Record(draft, order.Stage, today);
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        var inspection = recorded.Value;
        db.Inspections.Add(inspection);

        // R11: the order moves in this same transaction; a refusal rolls the inspection back with it.
        var moved = await stages.MoveAsync(orderId, inspection.StageAfter, cancellationToken);
        if (moved.IsFailure)
        {
            return moved.Error;
        }

        var outcome = inspection.Outcome.ToString().ToLowerInvariant();
        activity.Write(ActivityKind.Quality, ActivityTexts.InspectionRecorded(order.No, outcome), new ActivitySubject("inspections", inspection.Id, order.No));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var response = await InspectionReader.LoadAsync(db, masterData, inspection.Id, cancellationToken)
            ?? throw new InvalidOperationException("The inspection that was just saved is missing.");
        var state = await OrderStates.LoadAsync(db, orderId, cancellationToken) ?? throw new InvalidOperationException("The inspected order is missing.");
        return new RecordInspectionResponse(response, state);
    }
}
