using Rawaq.Application.Abstractions.Messaging;

namespace Rawaq.Application.Features.Analytics.Hits.Commands.IngestHit;

/// <summary>
/// R1 to R6: one page view from the public site. <c>Body</c> is the raw JSON the beacon sent (<c>text/plain</c> or JSON, at most 2 KB, parsed here by hand);
/// <c>Suppressed</c> is true when the request said Do Not Track or Global Privacy Control, or came from a robot: nothing is recorded and the answer is still a success.
/// </summary>
public sealed record IngestHitCommand(string? Body, bool Suppressed) : ICommand
{
    public const int MaxBodyBytes = 2048;
}
