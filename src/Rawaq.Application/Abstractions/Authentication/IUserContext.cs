namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>The employee executing the current request.</summary>
public interface IUserContext
{
    bool IsAuthenticated { get; }

    /// <summary>Null for anonymous requests and background jobs.</summary>
    Guid? UserId { get; }
}
