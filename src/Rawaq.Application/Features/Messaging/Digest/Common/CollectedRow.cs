namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>The payments of one day: their sum and number.</summary>
internal sealed class CollectedRow
{
    public decimal Total { get; set; }

    public long N { get; set; }
}
