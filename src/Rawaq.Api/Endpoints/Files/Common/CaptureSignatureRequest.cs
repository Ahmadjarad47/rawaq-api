using Rawaq.Domain.Files;

namespace Rawaq.Api.Endpoints.Files.Common;

/// <summary>A signature from a pad: the owner (job, service-ticket, order or survey), the signer's name and role, and the PNG as a data URL (<c>data:image/png;base64,…</c>) or plain base64.</summary>
public sealed record CaptureSignatureRequest(string? OwnerType, Guid OwnerId, string? SignerName, SignerRole? SignerRole, string? Image);
