using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Messaging.Digest.Common;

namespace Rawaq.Application.Features.Messaging.Digest.Queries.GetDigest;

/// <summary>The morning digest for a day (dashboard.view), the same content as the notification. <c>Day</c> null is today. Not cached: it is computed when asked.</summary>
public sealed record GetDigestQuery(DateOnly? Day) : IQuery<DigestResponse>;
