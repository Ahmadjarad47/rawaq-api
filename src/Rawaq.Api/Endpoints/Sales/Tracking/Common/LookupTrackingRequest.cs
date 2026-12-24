using Rawaq.Api.Infrastructure;

namespace Rawaq.Api.Endpoints.Sales.Tracking.Common;

/// <summary>Body of the public tracking lookup (part 27 R10): the order number, the customer's phone, and the e-mail the tracking messages go to. <c>website</c> is the hidden bot trap and must stay empty.</summary>
public sealed record LookupTrackingRequest(string? OrderNo, string? Phone, string? Website, string? Email = null) : IHoneypotRequest;
