namespace Rawaq.Infrastructure.Authentication;

/// <summary>Claim names of the access token (raw JWT names, no inbound mapping).</summary>
public static class JwtClaims
{
    public const string Subject = "sub";
    public const string SessionId = "sid";
    public const string Name = "name";
}
