namespace Rawaq.Application.Features.Sales.Orders.Common;

/// <summary>The contract project an order is a phase of (spec 20).</summary>
public sealed record OrderProjectRef(Guid Id, string No, string Name);
