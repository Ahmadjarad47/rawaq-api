namespace Rawaq.Domain.Sales;

/// <summary>What a manual status change needs besides the target (spec 22 R5 to R7): the clock, the default follow-up days, and the reason of a loss.</summary>
public sealed record QuoteStatusChange(DateTimeOffset Now, DateOnly Today, int FollowUpDays, string? LostReason = null, string? LostNote = null);
