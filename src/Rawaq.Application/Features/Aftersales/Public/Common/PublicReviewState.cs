namespace Rawaq.Application.Features.Aftersales.Public.Common;

/// <summary>What the public review page shows (R4): the form (<c>open</c>), the thank-you page (<c>submitted</c>) or the expired-link page (<c>expired</c>).</summary>
public enum PublicReviewState
{
    Open,
    Submitted,
    Expired,
}
