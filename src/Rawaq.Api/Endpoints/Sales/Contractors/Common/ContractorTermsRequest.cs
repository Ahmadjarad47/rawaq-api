namespace Rawaq.Api.Endpoints.Sales.Contractors.Common;

/// <summary>The body of the contractor terms: <c>discountPercent</c> 0..50, <c>defaultRetentionPercent</c> 0..20 (both with two decimals), <c>paymentTermsDays</c> 0..180, <c>notes</c> up to 300.</summary>
public sealed record ContractorTermsRequest(decimal? DiscountPercent, decimal? DefaultRetentionPercent, int? PaymentTermsDays, string? Notes);
