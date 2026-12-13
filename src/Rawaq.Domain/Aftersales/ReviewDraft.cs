namespace Rawaq.Domain.Aftersales;

/// <summary>What <see cref="Review.Prepare"/> needs: the order, the team and day of the last done installation, and the snapshots shown on the public site (the city of the customer, the main family of the order).</summary>
public sealed record ReviewDraft(Guid OrderId, Guid? TeamId, DateOnly InstalledOn, string? City, string? Family);
