namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>A low stock item of the digest, with the total count of low items on every row.</summary>
internal sealed class LowStockDigestRow
{
    public string Name { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public string Unit { get; set; } = string.Empty;

    public long Total { get; set; }
}
