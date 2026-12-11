using Rawaq.Domain.Sales;

namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>An order joined with the name of its customer, as the list query reads it (the derived values are computed in memory with today).</summary>
internal sealed class OrderRow
{
    public Guid Id { get; init; }

    public string No { get; init; } = string.Empty;

    public Guid CustomerId { get; init; }

    public string CustomerName { get; init; } = string.Empty;

    public string Site { get; init; } = string.Empty;

    public OrderStatus Status { get; init; }

    public int Stage { get; init; }

    public DateOnly OrderDate { get; init; }

    public DateOnly DueDate { get; init; }

    public int DoorCount { get; init; }

    public decimal Total { get; init; }

    public decimal Paid { get; init; }

    public string? InvoiceNo { get; init; }

    public DateTimeOffset? InvoicedAt { get; init; }

    public uint Version { get; init; }

    public Guid? ProjectId { get; init; }

    public string? Phase { get; init; }
}
