namespace Rawaq.Application.Abstractions.Authentication;

/// <summary>Whether accounts that must use two-step sign-in are held at the setup screen until they link an app (<c>Mfa:Enforce</c>).</summary>
public interface IMfaPolicy
{
    bool Enforced { get; }
}
