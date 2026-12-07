namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>What a create and an edit command have in common: the draft of the order, as the client sent it (nullable where a missing value is a field error).</summary>
public interface IOrderDraftCommand
{
    Guid CustomerId { get; }

    string Site { get; }

    DateOnly? DueDate { get; }

    string? Notes { get; }

    IReadOnlyList<OrderItemInput>? Items { get; }
}
