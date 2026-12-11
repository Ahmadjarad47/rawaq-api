namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>A late order of the digest, with the total count of late orders on every row.</summary>
internal sealed class OverdueRow
{
    public string OrderNo { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public int Days { get; set; }

    public long Total { get; set; }
}
