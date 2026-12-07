using Rawaq.Domain.Crm;

namespace Rawaq.Application.Features.Crm.Customers.Common;

/// <summary>A customer joined with its order totals (the left join of the list), before sorting and projecting.</summary>
internal sealed class CustomerRow
{
    public required Customer Customer { get; init; }

    public int Orders { get; init; }

    public decimal Total { get; init; }

    public decimal Paid { get; init; }
}
