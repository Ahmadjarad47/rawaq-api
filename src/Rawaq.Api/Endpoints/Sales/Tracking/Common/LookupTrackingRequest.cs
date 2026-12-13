using Rawaq.Api.Infrastructure;

namespace Rawaq.Api.Endpoints.Sales.Tracking.Common;

/// <summary>Body of the public tracking lookup (part 27 R10): the order number and the customer's phone. <c>website</c> is the hidden bot trap and must stay empty.</summary>
public sealed record LookupTrackingRequest(string? OrderNo, string? Phone, string? Website) : IHoneypotRequest;
