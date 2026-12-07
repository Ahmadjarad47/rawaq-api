namespace Rawaq.Domain.Inventory;

/// <summary>What a client sends for a purchase order: the supplier (free text, may be empty in a draft), the order date, the expected date, notes and the lines.</summary>
public sealed record PurchaseOrderDraft(string? Supplier, DateOnly Date, DateOnly ExpectedDate, string? Notes, IReadOnlyList<PoLineDraft> Lines);
