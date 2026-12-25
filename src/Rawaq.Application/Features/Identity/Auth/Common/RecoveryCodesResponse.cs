namespace Rawaq.Application.Features.Identity.Auth.Common;

/// <summary>The recovery codes in plain text, shown this one time.</summary>
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);
