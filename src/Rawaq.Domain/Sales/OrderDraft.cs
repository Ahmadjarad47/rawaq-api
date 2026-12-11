namespace Rawaq.Domain.Sales;

/// <summary>What a client sends for an order (create or edit). The number, the dates of the order, the stage, the status and the payments are never part of it.</summary>
public sealed record OrderDraft(Guid CustomerId, string Site, DateOnly DueDate, string? Notes, IReadOnlyList<OrderItemDraft> Items, Guid? ProjectId = null, string? Phase = null);
