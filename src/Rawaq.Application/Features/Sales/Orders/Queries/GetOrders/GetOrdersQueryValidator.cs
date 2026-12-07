using FluentValidation;
using Rawaq.Application.Features.Sales.Orders.Common;

namespace Rawaq.Application.Features.Sales.Orders.Queries.GetOrders;

internal sealed class GetOrdersQueryValidator : OrderFilterValidator<GetOrdersQuery>
{
    public GetOrdersQueryValidator() =>
        RuleFor(q => q.Include)
            .Must(v => OrderIncludes.Parse(v) is not null).WithMessage("include: items أو payments (قائمة مفصولة بفواصل).")
            .OverridePropertyName("include");
}
