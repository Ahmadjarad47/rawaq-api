namespace Rawaq.Domain.Sales;

/// <summary>What a client sends for the terms of a contractor.</summary>
public sealed record ContractorTermsDraft(decimal DiscountPercent, decimal DefaultRetentionPercent, int PaymentTermsDays, string? Notes);
