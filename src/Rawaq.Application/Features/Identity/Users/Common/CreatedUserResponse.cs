namespace Rawaq.Application.Features.Identity.Users.Common;

/// <summary>The new user and their temporary password (shown once; the user must change it at first sign-in).</summary>
public sealed record CreatedUserResponse(UserDetail User, string TempPassword);
