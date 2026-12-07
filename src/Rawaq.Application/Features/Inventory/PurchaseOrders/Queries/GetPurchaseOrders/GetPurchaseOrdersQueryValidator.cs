using FluentValidation;

namespace Rawaq.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrders;

internal sealed class GetPurchaseOrdersQueryValidator : AbstractValidator<GetPurchaseOrdersQuery>
{
    public GetPurchaseOrdersQueryValidator() =>
        RuleFor(q => q.Status)
            .Must(v => string.IsNullOrEmpty(v) || GetPurchaseOrdersQuery.Statuses.Contains(v)).WithMessage("الحالة: draft أو sent أو received أو cancelled.");
}
