namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>The temporary password (returned once, never stored in clear) and the user's new version for the ETag.</summary>
public sealed record ResetPasswordResponse(string TempPassword, uint Version);
