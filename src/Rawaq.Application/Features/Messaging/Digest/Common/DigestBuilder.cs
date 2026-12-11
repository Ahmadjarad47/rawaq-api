using Rawaq.Application.Abstractions.Notifications;

namespace Rawaq.Application.Features.Messaging.Digest.Common;

/// <summary>R18: asks every registered <see cref="IDigestSection"/> in order and keeps the ones that have something to say.</summary>
internal sealed class DigestBuilder(IEnumerable<IDigestSection> sections)
{
    public async Task<DigestResponse> BuildAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var blocks = new List<DigestBlock>();
        foreach (var section in sections.OrderBy(s => s.Order).ThenBy(s => s.Code, StringComparer.Ordinal))
        {
            if (await section.BuildAsync(day, cancellationToken) is { } block)
            {
                blocks.Add(block);
            }
        }

        return new DigestResponse(day, blocks.Count == 0 ? NotificationSeverity.Info : blocks.Max(b => b.Severity), blocks);
    }
}
