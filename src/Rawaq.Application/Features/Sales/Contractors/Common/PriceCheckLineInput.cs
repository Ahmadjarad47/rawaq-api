namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>One line of a price check: identifiers and dimensions only. <c>AccessoryIds</c> missing (null) means the default accessories, an empty list none (the same as a public quote line).</summary>
public sealed record PriceCheckLineInput(Guid ProductId, int Width, int Height, int Qty, IReadOnlyList<string>? AccessoryIds);
