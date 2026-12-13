using Rawaq.Application.Abstractions.Messaging;
using Rawaq.Application.Features.Sales.Tracking.Common;

namespace Rawaq.Application.Features.Sales.Tracking.Queries.GetPublicTracking;

/// <summary>Part 27 R2 to R9: the public tracking page of the order that owns <c>Token</c>. A malformed, unknown or switched-off token is <c>Tracking.NotFound</c>. Never cached on the server.</summary>
public sealed record GetPublicTrackingQuery(string Token) : IQuery<PublicTrackingResponse>;
