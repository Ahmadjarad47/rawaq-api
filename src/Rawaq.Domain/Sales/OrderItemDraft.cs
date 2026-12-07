namespace Rawaq.Domain.Sales;

/// <summary>One line as the client sends it. <c>Id</c> is set for an existing line of an edit and null for a new one (R6). The price is the client's (the staff decide it).</summary>
public sealed record OrderItemDraft(Guid? Id, Guid ProductId, int Qty, decimal UnitPrice, string? Color, int? Width, int? Height);
