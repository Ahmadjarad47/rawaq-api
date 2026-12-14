using Rawaq.Domain.Files;

namespace Rawaq.Application.Features.Files.Common;

/// <summary>Who signed and when (R12).</summary>
public sealed record AttachmentSignerResponse(string Name, SignerRole Role, DateTimeOffset SignedAt);
