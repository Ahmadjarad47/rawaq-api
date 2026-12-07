namespace Rawaq.Domain.Inventory;

/// <summary>What a client sends for a voucher: the order it is for (optional), the business date, a note and the lines (duplicates are merged, R9).</summary>
public sealed record VoucherDraft(Guid? OrderId, DateOnly Date, string? Note, IReadOnlyList<VoucherLineDraft> Lines);
