namespace Rawaq.Application.Features.Sales.Contractors.Common;

public sealed record PriceCheckResponse(IReadOnlyList<PriceCheckLineResponse> Lines, decimal Total);
