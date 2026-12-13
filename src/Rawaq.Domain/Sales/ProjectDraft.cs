namespace Rawaq.Domain.Sales;

/// <summary>What a client sends for a contract project (create or edit). The number, the status and the handover and release stamps are never part of it.</summary>
public sealed record ProjectDraft(Guid CustomerId, string Name, string Site, decimal RetentionPercent, int RetentionMonths, DateOnly? ExpectedHandover, string? Notes);
