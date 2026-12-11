namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>The quotes that are still <c>new</c>: how many and the sum of their totals.</summary>
internal sealed class NewQuotesRow
{
    public long N { get; set; }

    public decimal Total { get; set; }
}
