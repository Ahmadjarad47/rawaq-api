namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>The jobs of a day for one kind (<c>delivery</c> or <c>installation</c>).</summary>
internal sealed class JobsDigestRow
{
    public string Kind { get; set; } = string.Empty;

    public long N { get; set; }
}
