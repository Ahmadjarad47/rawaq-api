namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>The user executing the current request (empty for anonymous requests and background jobs).</summary>
public interface IUserContext
{
    bool IsAuthenticated { get; }

    /// <summary>Null for anonymous requests and background jobs.</summary>
    Guid? UserId { get; }

    /// <summary>The session (refresh-token family) the access token belongs to.</summary>
    Guid? SessionId { get; }

    /// <summary>Display name, snapshotted into the audit log.</summary>
    string? UserName { get; }

    string? IpAddress { get; }
}
