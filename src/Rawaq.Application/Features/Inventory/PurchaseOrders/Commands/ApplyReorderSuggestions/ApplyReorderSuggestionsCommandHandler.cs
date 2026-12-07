using Rawaq.Application.Abstractions.Data;
using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Abstractions.Time;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;
using Rawaq.Domain.Inventory;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Commands.ApplyReorderSuggestions;

internal sealed class ApplyReorderSuggestionsCommandHandler(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IDbLocks locks,
    ReorderSuggester suggester,
    PoNumbers numbers,
    IClock clock) : ICommandHandler<ApplyReorderSuggestionsCommand, IReadOnlyList<PoResponse>>
{
    public const int LeadDays = 7;

    public async ValueTask<Result<IReadOnlyList<PoResponse>>> Handle(ApplyReorderSuggestionsCommand command, CancellationToken cancellationToken)
    {
        // Two applies at once would both see the same shortage and buy it twice: the lock makes the second one see the first one's drafts as quantity on order.
        await locks.AcquireAsync(PoLocks.Suggestions, cancellationToken);
        var suggestions = await suggester.ComputeAsync(command.IncludeBom, cancellationToken);
        if (suggestions.Count == 0)
        {
            return PurchaseOrderErrors.NothingToSuggest;
        }

        var today = clock.Today;
        var created = new List<PurchaseOrder>();
        foreach (var supplier in suggestions)
        {
            var draft = new PurchaseOrderDraft(supplier.Supplier, today, today.AddDays(LeadDays), null, [.. supplier.Lines.Select(l => new PoLineDraft(l.ItemId, l.Qty, l.UnitCost))]);
            var order = PurchaseOrder.Create(await numbers.NextAsync(cancellationToken), draft);
            if (order.IsFailure)
            {
                return order.Error;
            }

            db.PurchaseOrders.Add(order.Value);
            created.Add(order.Value);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var responses = new List<PoResponse>();
        foreach (var order in created)
        {
            responses.Add(await PoReader.LoadAsync(db, order.Id, cancellationToken) ?? throw new InvalidOperationException("The purchase order that was just saved is missing."));
        }

        return responses;
    }
}
