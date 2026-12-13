namespace Rawaq.Domain.Files;

/// <summary>The person behind a signature (R12): the name, the role and the server time of the signature.</summary>
public sealed record Signer(string Name, SignerRole Role, DateTimeOffset SignedAt);
