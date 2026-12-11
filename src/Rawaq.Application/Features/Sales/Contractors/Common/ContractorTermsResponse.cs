namespace Rawaq.Application.Features.Sales.Contractors.Common;

/// <summary>The terms of a contractor (spec 20 section 2.3). <c>Version</c> is the ETag of the terms.</summary>
public sealed record ContractorTermsResponse(decimal DiscountPercent, decimal DefaultRetentionPercent, int PaymentTermsDays, string? Notes, uint Version);
