using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Inventory.PurchaseOrders.Common;
using Rawaq.Domain.Common;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetReorderSuggestions;

internal sealed class GetReorderSuggestionsQueryHandler(ReorderSuggester suggester) : IQueryHandler<GetReorderSuggestionsQuery, IReadOnlyList<SupplierSuggestion>>
{
    public async ValueTask<Result<IReadOnlyList<SupplierSuggestion>>> Handle(GetReorderSuggestionsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await suggester.ComputeAsync(query.IncludeBom, cancellationToken));
}
