namespace Rawaq.Application.Abstractions.Documents;

/// <summary>An order with no invoice yet, listed apart on the statement (its payments already count as credit).</summary>
public sealed record StatementPendingOrder(string OrderNo, DateOnly OrderDate, string? ProjectNo, string? Phase, decimal Total, decimal Paid);
