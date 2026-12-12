using Rawaq.Api.Infrastructure;

namespace Rawaq.Api.Endpoints.Aftersales.Common;

/// <summary>Body of a public service request. <c>website</c> is the hidden bot trap and must stay empty.</summary>
public sealed record PublicServiceRequest(string? Name, string? Phone, string? Description, string? Website) : IHoneypotRequest;
